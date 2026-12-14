using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace StrmAssistant.Common
{
    /// <summary>
    /// Lightweight reflection bridge to Emby's built-in SQLitePCL.pretty engine (with FTS5).
    /// Avoids bundling native sqlite3 binaries and works across amd64/arm64/armv7 and Emby 4.10/4.11+.
    /// </summary>
    public sealed class EmbySqliteDb : IDisposable
    {
        private static readonly object StaticInitLock = new();
        private static bool _typesInitialized;
        private static MethodInfo _openMethod;
        private static Type _connectionFlagsType;
        private static MethodInfo _executeMethod;
        private static MethodInfo _prepareMethod;
        private static PropertyInfo _bindParametersProp;
        private static PropertyInfo _bindIndexerProp;
        private static MethodInfo _bindStringMethod;
        private static MethodInfo _bindInt64Method;
        private static MethodInfo _bindInt32Method;
        private static MethodInfo _bindDoubleMethod;
        private static MethodInfo _bindBytesMethod;
        private static MethodInfo _bindNullMethod;
        private static MethodInfo _moveNextMethod;
        private static PropertyInfo _currentProp;
        private static MethodInfo _isDbNullMethod;
        private static MethodInfo _getInt64Method;
        private static MethodInfo _getIntMethod;
        private static MethodInfo _getDoubleMethod;
        private static MethodInfo _getStringMethod;
        private static MethodInfo _getBlobMethod;

        private readonly object _connLock = new();
        private IDisposable _connection;
        private bool _disposed;

        public string DatabasePath { get; }

        public EmbySqliteDb(string databasePath)
        {
            DatabasePath = databasePath;
            var dir = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            EnsureTypes();
            var flags = Enum.ToObject(_connectionFlagsType, 2 | 4 | 65536); // ReadWrite | Create | FullMutex
            _connection = (IDisposable)_openMethod.Invoke(null, new object[] { databasePath, flags, null, true });

            Execute("PRAGMA journal_mode = WAL;");
            Execute("PRAGMA synchronous = NORMAL;");
            Execute("PRAGMA temp_store = MEMORY;");
            Execute("PRAGMA busy_timeout = 10000;");
        }

        private static void EnsureTypes()
        {
            if (_typesInitialized)
            {
                return;
            }

            lock (StaticInitLock)
            {
                if (_typesInitialized)
                {
                    return;
                }

                var asm = AppDomain.CurrentDomain.GetAssemblies()
                    .FirstOrDefault(a => string.Equals(a.GetName().Name, "SQLitePCL.pretty", StringComparison.OrdinalIgnoreCase))
                    ?? Assembly.Load("SQLitePCL.pretty");

                var sqlite3Type = asm.GetType("SQLitePCL.pretty.SQLite3", true);
                _connectionFlagsType = asm.GetType("SQLitePCL.pretty.ConnectionFlags", true);
                var dbConnExtType = asm.GetType("SQLitePCL.pretty.DatabaseConnection", true);
                var iDbConnType = asm.GetType("SQLitePCL.pretty.IDatabaseConnection", true);
                var iStmtType = asm.GetType("SQLitePCL.pretty.IStatement", true);
                var iResultSetType = asm.GetType("SQLitePCL.pretty.IResultSet", true);
                var iBindParamType = asm.GetType("SQLitePCL.pretty.IBindParameter", true);
                var bindDictType = asm.GetType("SQLitePCL.pretty.BindParameterOrderedDictionary", true);

                _openMethod = sqlite3Type.GetMethod(
                    "Open",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(string), _connectionFlagsType, typeof(string), typeof(bool) },
                    null);

                _executeMethod = dbConnExtType.GetMethod(
                    "Execute",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { iDbConnType, typeof(string) },
                    null);

                _prepareMethod = dbConnExtType.GetMethod(
                    "PrepareStatement",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { iDbConnType, typeof(string) },
                    null);

                _bindParametersProp = iStmtType.GetProperty("BindParameters");
                _bindIndexerProp = bindDictType.GetProperties()
                    .First(p => p.GetIndexParameters().Length == 1 && p.GetIndexParameters()[0].ParameterType == typeof(int));

                _bindStringMethod = iBindParamType.GetMethod("Bind", new[] { typeof(string) });
                _bindInt64Method = iBindParamType.GetMethod("Bind", new[] { typeof(long) });
                _bindInt32Method = iBindParamType.GetMethod("Bind", new[] { typeof(int) });
                _bindDoubleMethod = iBindParamType.GetMethod("Bind", new[] { typeof(double) });
                _bindBytesMethod = iBindParamType.GetMethod("Bind", new[] { typeof(byte[]) });
                _bindNullMethod = iBindParamType.GetMethod("BindNull", Type.EmptyTypes);

                _moveNextMethod = typeof(IEnumerator).GetMethod("MoveNext");
                var iEnumGeneric = typeof(IEnumerator<>).MakeGenericType(iResultSetType);
                _currentProp = iEnumGeneric.GetProperty("Current");

                _isDbNullMethod = iResultSetType.GetMethod("IsDBNull", new[] { typeof(int) });
                _getInt64Method = iResultSetType.GetMethod("GetInt64", new[] { typeof(int) });
                _getIntMethod = iResultSetType.GetMethod("GetInt", new[] { typeof(int) });
                _getDoubleMethod = iResultSetType.GetMethod("GetDouble", new[] { typeof(int) });
                _getStringMethod = iResultSetType.GetMethod("GetString", new[] { typeof(int) });
                _getBlobMethod = iResultSetType.GetMethod("GetBlob", new[] { typeof(int) });

                _typesInitialized = true;
            }
        }

        public void Execute(string sql, params object[] parameters)
        {
            var trimmed = sql.Trim().TrimEnd(';').Trim();
            lock (_connLock)
            {
                CheckNotDisposed();
                if (parameters == null || parameters.Length == 0)
                {
                    _executeMethod.Invoke(null, new object[] { _connection, trimmed });
                    return;
                }

                using var stmt = (IDisposable)_prepareMethod.Invoke(null, new object[] { _connection, trimmed });
                BindParams(stmt, parameters);
                _moveNextMethod.Invoke(stmt, null);
            }
        }

        public void RunInTransaction(Action<TransactionScope> action)
        {
            lock (_connLock)
            {
                CheckNotDisposed();
                _executeMethod.Invoke(null, new object[] { _connection, "BEGIN IMMEDIATE;" });
                try
                {
                    action(new TransactionScope(this));
                    _executeMethod.Invoke(null, new object[] { _connection, "COMMIT;" });
                }
                catch
                {
                    try
                    {
                        _executeMethod.Invoke(null, new object[] { _connection, "ROLLBACK;" });
                    }
                    catch
                    {
                        // ignore rollback errors
                    }

                    throw;
                }
            }
        }

        public List<T> Query<T>(string sql, Func<RowReader, T> mapper, params object[] parameters)
        {
            var trimmed = sql.Trim().TrimEnd(';').Trim();
            lock (_connLock)
            {
                CheckNotDisposed();
                var list = new List<T>();
                using var stmt = (IDisposable)_prepareMethod.Invoke(null, new object[] { _connection, trimmed });
                if (parameters != null && parameters.Length > 0)
                {
                    BindParams(stmt, parameters);
                }

                while ((bool)_moveNextMethod.Invoke(stmt, null))
                {
                    var row = _currentProp.GetValue(stmt);
                    list.Add(mapper(new RowReader(row)));
                }

                return list;
            }
        }

        public T QueryScalar<T>(string sql, T defaultValue, params object[] parameters)
        {
            var rows = Query(sql, r =>
            {
                if (r.IsNull(0))
                {
                    return defaultValue;
                }

                if (typeof(T) == typeof(long))
                {
                    return (T)(object)r.GetInt64(0);
                }

                if (typeof(T) == typeof(int))
                {
                    return (T)(object)r.GetInt32(0);
                }

                if (typeof(T) == typeof(double))
                {
                    return (T)(object)r.GetDouble(0);
                }

                if (typeof(T) == typeof(string))
                {
                    return (T)(object)r.GetString(0);
                }

                return defaultValue;
            }, parameters);

            return rows.Count > 0 ? rows[0] : defaultValue;
        }

        private void ExecuteUnlocked(string sql, object[] parameters)
        {
            var trimmed = sql.Trim().TrimEnd(';').Trim();
            if (parameters == null || parameters.Length == 0)
            {
                _executeMethod.Invoke(null, new object[] { _connection, trimmed });
                return;
            }

            using var stmt = (IDisposable)_prepareMethod.Invoke(null, new object[] { _connection, trimmed });
            BindParams(stmt, parameters);
            _moveNextMethod.Invoke(stmt, null);
        }

        private static void BindParams(object stmt, object[] parameters)
        {
            var bindDict = _bindParametersProp.GetValue(stmt);
            for (var i = 0; i < parameters.Length; i++)
            {
                var bindParam = _bindIndexerProp.GetValue(bindDict, new object[] { i });
                var val = parameters[i];
                if (val == null || val == DBNull.Value)
                {
                    _bindNullMethod.Invoke(bindParam, null);
                }
                else if (val is string s)
                {
                    _bindStringMethod.Invoke(bindParam, new object[] { s });
                }
                else if (val is long l)
                {
                    _bindInt64Method.Invoke(bindParam, new object[] { l });
                }
                else if (val is int n)
                {
                    _bindInt32Method.Invoke(bindParam, new object[] { n });
                }
                else if (val is double d)
                {
                    _bindDoubleMethod.Invoke(bindParam, new object[] { d });
                }
                else if (val is byte[] b)
                {
                    _bindBytesMethod.Invoke(bindParam, new object[] { b });
                }
                else if (val is bool bo)
                {
                    _bindInt32Method.Invoke(bindParam, new object[] { bo ? 1 : 0 });
                }
                else
                {
                    _bindStringMethod.Invoke(bindParam, new object[] { val.ToString() });
                }
            }
        }

        private void CheckNotDisposed()
        {
            if (_disposed || _connection == null)
            {
                throw new ObjectDisposedException(nameof(EmbySqliteDb));
            }
        }

        public void Dispose()
        {
            lock (_connLock)
            {
                if (_disposed)
                {
                    return;
                }

                _disposed = true;
                try
                {
                    _connection?.Dispose();
                }
                catch
                {
                    // ignore dispose errors
                }

                _connection = null;
            }
        }

        public sealed class TransactionScope
        {
            private readonly EmbySqliteDb _db;

            internal TransactionScope(EmbySqliteDb db)
            {
                _db = db;
            }

            public void Execute(string sql, params object[] parameters)
            {
                _db.ExecuteUnlocked(sql, parameters);
            }
        }

        public readonly struct RowReader
        {
            private readonly object _row;

            internal RowReader(object row)
            {
                _row = row;
            }

            public bool IsNull(int index) => (bool)_isDbNullMethod.Invoke(_row, new object[] { index });
            public long GetInt64(int index) => IsNull(index) ? 0L : (long)_getInt64Method.Invoke(_row, new object[] { index });
            public int GetInt32(int index) => IsNull(index) ? 0 : (int)_getIntMethod.Invoke(_row, new object[] { index });
            public double GetDouble(int index) => IsNull(index) ? 0d : (double)_getDoubleMethod.Invoke(_row, new object[] { index });
            public string GetString(int index) => IsNull(index) ? string.Empty : (string)_getStringMethod.Invoke(_row, new object[] { index });

            public byte[] GetBlob(int index)
            {
                if (IsNull(index))
                {
                    return Array.Empty<byte>();
                }

                // ReadOnlySpan<byte> cannot be boxed directly through Invoke cleanly in all runtimes;
                // store binary blobs as Base64 text or use delegate helper.
                var result = _getStringMethod.Invoke(_row, new object[] { index }) as string;
                return string.IsNullOrEmpty(result) ? Array.Empty<byte>() : Convert.FromBase64String(result);
            }
        }
    }
}
