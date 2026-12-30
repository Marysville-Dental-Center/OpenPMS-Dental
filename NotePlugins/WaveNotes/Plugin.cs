// WaveNotes: the plug-in's entry point (WaveNotes.Plugin): toolbar button and right-click entry.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using System.Windows.Forms;
using NotePlugins;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace WaveNotes
{
    /// <summary>
    /// The entry point the program's plug-in loader finds (WpfControlsOD\Bridges\PluginLoader.cs, OpenPmsDentalBusiness\Plugins\Plugins.cs):
    /// it loads WaveNotes.dll and creates "WaveNotes.Plugin". Records a visit, sends the audio to Wave (wave.co) and puts Wave's SOAP draft in
    /// the note window to review and save. Its settings are its program link's properties (WaveSettings); it works only when Enabled is 1 and
    /// an API Key is stored.
    ///
    /// Everything here runs on the program's UI thread. Exceptions thrown from these overrides are caught by Plugins and routed to
    /// HookException; they never reach the program's own code.
    /// </summary>
    public class Plugin : PluginBase
    {
        private const string DllFileName = PluginInfo.Name + ".dll";
        private const string MenuItemTag = "WaveNotes.Record";

        private WeakReference<Control> _chartModule;
        private readonly NoteLauncher _launcher;
        // The settings the next window's panel gets, read just before NoteLauncher.Show.
        private WaveSettings _nextSettings;
        private bool _hasShownError;

        public Plugin()
        {
            _launcher = new NoteLauncher(patient => new WavePanel(patient, Security.CurUser.UserNum, _nextSettings, _nextSettings.ToConnection()),
                getOptions: null);
        }

        /// <summary>Set by the loader once, at startup: adds WaveNotes' settings rows to its program link when they are missing.</summary>
        public override Form Host
        {
            get => base.Host;
            set
            {
                base.Host = value;
                try
                {
                    Program program = PluginProgram.Find(DllFileName);
                    if (program != null)
                    {
                        PluginProgram.EnsureDefaults(program.ProgramNum, WaveSettings.Defaults);
                    }
                }
                catch (Exception e) when (!(e is OutOfMemoryException))
                {
                    ErrorLog.Write(e); // WaveNotes stays off; never stop the program's startup
                }
            }
        }

        /// <summary>The program link's toolbar button.</summary>
        public override void LaunchToolbarButton(long patNum)
        {
            OpenRecording(Host, patNum, ChartSupport.GetSelectedChartProcNums(_chartModule).FirstOrDefault());
        }

        public override bool HookAddCode(object sender, string hookName, params object[] parameters)
        {
            switch (hookName)
            {
                case "ContrChart.InitializeOnStartup_end":
                    if (sender is Control chart)
                    {
                        _chartModule = new WeakReference<Control>(chart);
                    }
                    break;
                case "ContrChart.gridProg_MouseUp_end":
                    // parameters: menuProgRight (ContextMenuStrip), gridProg (GridOld), Pd.Patient
                    AddProgressNotesMenuItem(parameters);
                    break;
            }
            return false;
        }

        public override void HookException(Exception e)
        {
            ErrorLog.Write(e);
            if (_hasShownError)
            {
                return;
            }
            _hasShownError = true;
            MessageBox.Show(Host, "The WaveNotes plug-in hit an error and skipped an action. Details were written to\r\n" + ErrorLog.PathForDisplay,
                "WaveNotes");
        }

        /// <summary>The settings of WaveNotes' program link, after encrypting a key typed as plain text. Null when there is no program link.</summary>
        private static WaveSettings LoadSettings()
        {
            Program program = PluginProgram.Find(DllFileName);
            if (program == null)
            {
                return null;
            }
            WaveSettings.EncryptTypedKey(program.ProgramNum);
            return WaveSettings.Load(program.ProgramNum);
        }

        private void OpenRecording(IWin32Window owner, long patNum, long procNum)
        {
            WaveSettings settings = LoadSettings();
            if (settings == null || !settings.IsReady)
            {
                MessageBox.Show(owner, (settings?.NotReadyReason ?? "WaveNotes has no enabled program link.") + "\r\n\r\n"
                    + "In Setup > Program Links, open WaveNotes' link and set API Key (needs the Manage High Security Program Properties "
                    + "permission) and Enabled to 1.", PluginInfo.WindowTitle);
                return;
            }
            _nextSettings = settings;
            _launcher.Show(owner, patNum, procNum);
        }

        private void AddProgressNotesMenuItem(object[] parameters)
        {
            if (parameters == null || parameters.Length < 3 || !(parameters[0] is ContextMenuStrip menu) || !(parameters[1] is GridOld grid))
            {
                return;
            }
            Patient patient = parameters[2] as Patient;
            Program program = PluginProgram.Find(DllFileName);
            bool isReady = program != null && WaveSettings.Load(program.ProgramNum).IsReady;
            if (patient == null || !isReady)
            {
                ChartSupport.ReplaceMenuItem(menu, MenuItemTag, null, null);
                return;
            }
            long patNum = patient.PatNum;
            ChartSupport.ReplaceMenuItem(menu, MenuItemTag, "Record visit (Wave)...",
                (s, e) => OpenRecording(grid.FindForm(), patNum, ChartSupport.GetSelectedProcNums(grid).FirstOrDefault()));
        }
    }
}
