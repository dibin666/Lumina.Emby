using System;
using System.Threading.Tasks;
using MediaBrowser.Model.Dto;
using MediaBrowser.Model.Events;
using MediaBrowser.Model.GenericEdit;
using MediaBrowser.Model.Plugins.UI.Views;

namespace Lumina.Emby.UI
{
    /// <summary>
    /// Base class for native Emby PluginUI modal dialogs, mirroring <see cref="PluginPageViewBase"/>.
    /// </summary>
    public abstract class PluginDialogViewBase : IPluginDialogView, IPluginViewWithOptions, IDisposable
    {
        public event EventHandler<GenericEventArgs<IPluginUIView>> UIViewInfoChanged;

        private readonly PluginViewOptions _viewOptions = new();

        protected PluginDialogViewBase(string pluginId)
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

        public virtual PluginViewOptions ViewOptions => _viewOptions;

        public virtual bool AllowCancel { get; set; } = true;
        public virtual bool AllowOk { get; set; } = true;
        public bool ShowDialogFullScreen => false;

        public virtual bool IsCommandAllowed(string commandKey) => true;

        public virtual Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            return Task.FromResult<IPluginUIView>(null);
        }

        public virtual Task Cancel()
        {
            return Task.CompletedTask;
        }

        public virtual Task OnCancelCommand()
        {
            return Task.CompletedTask;
        }

        public virtual Task OnOkCommand(string providerId, string commandId, string data)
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
