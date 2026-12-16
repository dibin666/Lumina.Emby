using System;
using System.Threading.Tasks;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Events;
using MediaBrowser.Model.GenericEdit;
using MediaBrowser.Model.Plugins.UI.Views;

namespace Lumina.Emby.UI
{
    public abstract class PluginPageViewBase : IPluginPageView, IDisposable
    {
        public event EventHandler<GenericEventArgs<IPluginUIView>> UIViewInfoChanged;

        protected PluginPageViewBase(string pluginId)
        {
            PluginId = pluginId;
            OwnerDeviceId = GenericUiSessionContext.CurrentRequestDeviceId;
        }

        internal string OwnerDeviceId { get; set; }

        public string PluginId { get; }
        public virtual string Caption => "Lumina";
        public virtual string SubCaption => string.Empty;
        public IEditableObject ContentData { get; set; }
        public virtual UserDto User { get; set; }
        public string RedirectViewUrl { get; set; }

        public virtual bool ShowSave { get; set; } = true;
        public virtual bool ShowBack { get; set; } = false;
        public virtual bool AllowSave { get; set; } = true;
        public virtual bool AllowBack { get; set; } = false;

        public virtual bool IsCommandAllowed(string commandKey) => true;

        public virtual Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            return Task.FromResult<IPluginUIView>(null);
        }

        public virtual Task<IPluginUIView> OnSaveCommand(string itemId, string commandId, string data)
        {
            return Task.FromResult<IPluginUIView>(this);
        }

        public virtual Task Cancel()
        {
            return Task.CompletedTask;
        }

        public virtual void OnDialogResult(IPluginUIView dialogView, bool completedOk, object data)
        {
        }

        protected void RaiseUIViewInfoChanged()
        {
            try
            {
                using (GenericUiSessionContext.PushBroadcastDevice(OwnerDeviceId))
                {
                    UIViewInfoChanged?.Invoke(this, new GenericEventArgs<IPluginUIView>(this));
                }
            }
            catch
            {
                // ignore disconnected view listeners
            }
        }

        public virtual void Dispose()
        {
            UIViewInfoChanged = null;
        }
    }
}
