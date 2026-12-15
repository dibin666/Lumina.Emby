using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Emby.Web.GenericEdit.Common;
using MediaBrowser.Model.Plugins.UI.Views;
using Lumina.Emby.Common;
using Lumina.Emby.Configuration;

namespace Lumina.Emby.UI
{
    public sealed class IntroSkipSettingsPageView : PluginPageViewBase
    {
        private readonly Plugin _plugin;

        public override string Caption => "Lumina.Emby";
        public override string SubCaption => LuminaLocalization.T("intro.title");

        public IntroSkipSettingsPageView(Plugin plugin) : base(plugin.Id.ToString("N"))
        {
            _plugin = plugin;
            ShowSave = true;
            AllowSave = true;
            ContentData = BuildOptions();
        }

        private IntroSkipOptions BuildOptions()
        {
            var cfg = _plugin.ConfigStore?.CloneCurrent() ?? new PluginConfiguration();
            var opts = new IntroSkipOptions
            {
                EnableIntroOutroTakeover = cfg.EnableIntroOutroTakeover,
                MaxConcurrency = cfg.MaxConcurrency,
                DetectionStrategy = cfg.DetectionStrategy.ToString(),
                DetectIntro = cfg.DetectIntro,
                DetectOutro = cfg.DetectOutro,
                IntroSearchMinutes = cfg.IntroSearchMinutes,
                OutroSearchMinutes = cfg.OutroSearchMinutes,
                EnableBoundaryRefinement = cfg.EnableBoundaryRefinement,
                EnableBlackFrameFallback = cfg.EnableBlackFrameFallback,
                AutoDetectOnNewEpisode = cfg.AutoDetectOnNewEpisode,
                OverwriteExistingMarkers = cfg.OverwriteExistingMarkers,
                IncludedLibraries = cfg.IncludedLibraries ?? string.Empty
            };

            var libList = new List<EditorSelectOption>();
            try
            {
                var vfs = _plugin.LibraryManager?.GetVirtualFolders();
                if (vfs != null)
                {
                    foreach (var vf in vfs)
                    {
                        if (!string.IsNullOrEmpty(vf.Name))
                        {
                            libList.Add(new EditorSelectOption
                            {
                                Value = vf.ItemId ?? vf.Name,
                                Name = vf.Name,
                                IsEnabled = true
                            });
                        }
                    }
                }
            }
            catch
            {
                // ignore
            }

            opts.LibrarySelectList = libList;
            return opts;
        }

        public override Task<IPluginUIView> OnSaveCommand(string itemId, string commandId, string data)
        {
            if (ContentData is IntroSkipOptions opts && _plugin.ConfigStore != null)
            {
                _plugin.ConfigStore.Update(cfg =>
                {
                    cfg.EnableIntroOutroTakeover = opts.EnableIntroOutroTakeover;
                    cfg.MaxConcurrency = opts.MaxConcurrency;
                    if (Enum.TryParse<DetectionStrategy>(opts.DetectionStrategy, true, out var st))
                    {
                        cfg.DetectionStrategy = st;
                    }

                    cfg.DetectIntro = opts.DetectIntro;
                    cfg.DetectOutro = opts.DetectOutro;
                    cfg.IntroSearchMinutes = opts.IntroSearchMinutes;
                    cfg.OutroSearchMinutes = opts.OutroSearchMinutes;
                    cfg.EnableBoundaryRefinement = opts.EnableBoundaryRefinement;
                    cfg.EnableBlackFrameFallback = opts.EnableBlackFrameFallback;
                    cfg.AutoDetectOnNewEpisode = opts.AutoDetectOnNewEpisode;
                    cfg.OverwriteExistingMarkers = opts.OverwriteExistingMarkers;
                    cfg.IncludedLibraries = opts.IncludedLibraries ?? string.Empty;
                });
            }

            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }

        public override Task<IPluginUIView> RunCommand(string itemId, string commandId, string data)
        {
            if (commandId == "StartIntroDetection")
            {
                _plugin.IntroDetectionEngine?.StartBackgroundRun();
            }
            else if (commandId == "ClearIntroCache")
            {
                _plugin.IntroDetectionEngine?.CacheRepository?.ClearAll();
            }
            else
            {
                return Task.FromResult<IPluginUIView>(null);
            }

            ContentData = BuildOptions();
            RaiseUIViewInfoChanged();
            return Task.FromResult<IPluginUIView>(this);
        }
    }
}
