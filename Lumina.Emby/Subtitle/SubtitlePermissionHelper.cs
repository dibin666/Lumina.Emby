using System;
using System.Collections.Generic;
using System.Linq;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Library;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.Subtitle
{
    /// <summary>
    /// Evaluates and persists per-user permissions for accessing the subtitle translation entry point.
    /// Policy:
    /// - Administrators are granted access by default (unless explicitly placed in SubtitleDeniedUserIds).
    /// - Non-administrator users are denied by default (must be explicitly added to SubtitleAllowedUserIds).
    /// </summary>
    public static class SubtitlePermissionHelper
    {
        private static readonly char[] Separators = { ',', ';', '|' };

        public static string NormalizeUserId(User user)
        {
            if (user == null)
            {
                return string.Empty;
            }

            if (user.Id != Guid.Empty)
            {
                return user.Id.ToString("N");
            }

            return user.InternalId > 0 ? user.InternalId.ToString() : string.Empty;
        }

        public static HashSet<string> ParseUserIdSet(string raw)
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return set;
            }

            foreach (var part in raw.Split(Separators, StringSplitOptions.RemoveEmptyEntries))
            {
                var trimmed = part.Trim();
                if (string.IsNullOrEmpty(trimmed))
                {
                    continue;
                }

                if (Guid.TryParse(trimmed, out var guid))
                {
                    set.Add(guid.ToString("N"));
                }
                else
                {
                    set.Add(trimmed);
                }
            }

            return set;
        }

        public static bool IsAdministrator(User user, IUserManager userManager = null)
        {
            if (user == null)
            {
                return false;
            }

            try
            {
                var policy = userManager?.GetUserPolicy(user) ?? user.Policy;
                return policy?.IsAdministrator ?? false;
            }
            catch
            {
                try
                {
                    return user.Policy?.IsAdministrator ?? false;
                }
                catch
                {
                    return false;
                }
            }
        }

        public static bool MatchesUser(User user, HashSet<string> idSet)
        {
            if (user == null || idSet == null || idSet.Count == 0)
            {
                return false;
            }

            if (user.Id != Guid.Empty && idSet.Contains(user.Id.ToString("N")))
            {
                return true;
            }

            if (user.InternalId > 0 && idSet.Contains(user.InternalId.ToString()))
            {
                return true;
            }

            return false;
        }

        public static bool CanUserTranslateSubtitles(User user, PluginConfiguration cfg, IUserManager userManager = null)
        {
            if (user == null)
            {
                return false;
            }

            cfg ??= new PluginConfiguration();

            if (IsAdministrator(user, userManager))
            {
                var denied = ParseUserIdSet(cfg.SubtitleDeniedUserIds);
                return !MatchesUser(user, denied);
            }

            var allowed = ParseUserIdSet(cfg.SubtitleAllowedUserIds);
            return MatchesUser(user, allowed);
        }

        public static string BuildEffectiveAuthorizedUserIds(IEnumerable<User> users, PluginConfiguration cfg, IUserManager userManager = null)
        {
            if (users == null)
            {
                return string.Empty;
            }

            var ids = new List<string>();
            foreach (var user in users)
            {
                if (user == null)
                {
                    continue;
                }

                if (CanUserTranslateSubtitles(user, cfg, userManager))
                {
                    var norm = NormalizeUserId(user);
                    if (!string.IsNullOrEmpty(norm))
                    {
                        ids.Add(norm);
                    }
                }
            }

            return string.Join(",", ids);
        }

        public static void ApplyAuthorizedUserSelection(
            string selectedRaw,
            IEnumerable<User> users,
            PluginConfiguration cfg,
            IUserManager userManager = null)
        {
            if (cfg == null || users == null)
            {
                return;
            }

            var userList = users.Where(u => u != null).ToList();
            if (userList.Count == 0)
            {
                return;
            }

            var selectedSet = ParseUserIdSet(selectedRaw);
            var allowedNonAdmins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var deniedAdmins = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var user in userList)
            {
                var normId = NormalizeUserId(user);
                if (string.IsNullOrEmpty(normId))
                {
                    continue;
                }

                var isSelected = MatchesUser(user, selectedSet);
                if (IsAdministrator(user, userManager))
                {
                    if (!isSelected)
                    {
                        deniedAdmins.Add(normId);
                    }
                }
                else
                {
                    if (isSelected)
                    {
                        allowedNonAdmins.Add(normId);
                    }
                }
            }

            cfg.SubtitleAllowedUserIds = string.Join(",", allowedNonAdmins.OrderBy(x => x, StringComparer.Ordinal));
            cfg.SubtitleDeniedUserIds = string.Join(",", deniedAdmins.OrderBy(x => x, StringComparer.Ordinal));
        }
    }
}
