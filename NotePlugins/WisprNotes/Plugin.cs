// WisprNotes: the plug-in's entry point (WisprNotes.Plugin): toolbar button and right-click entries.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Linq;
using System.Windows.Forms;
using NotePlugins;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace WisprNotes
{
    /// <summary>
    /// The entry point the program's plug-in loader finds (WpfControlsOD\Bridges\PluginLoader.cs, OpenPmsDentalBusiness\Plugins\Plugins.cs):
    /// it loads WisprNotes.dll and creates "WisprNotes.Plugin". Adds a dictation window for clinical notes that Wispr Flow (the user's own
    /// dictation app) types into. This plug-in sends nothing anywhere.
    ///
    /// Everything here runs on the program's UI thread. Exceptions thrown from these overrides are caught by Plugins and routed to
    /// HookException; they never reach the program's own code.
    /// </summary>
    public class Plugin : PluginBase
    {
        private const string MenuItemTag = "WisprNotes.Dictate";

        // ControlChart instance captured from ContrChart.InitializeOnStartup_end, to read the progress-notes selection when the program link's
        // toolbar button is clicked (Plugins.LaunchToolbarButton only passes patNum).
        private WeakReference<Control> _chartModule;
        private readonly NoteLauncher _launcher;
        private bool _hasShownError;

        public Plugin()
        {
            _launcher = new NoteLauncher(makePanel: null, getOptions: () => WisprSettings.Load().ToNoteFormOptions());
        }

        /// <summary>Set by the loader once, at startup: adds WisprNotes' settings rows to its program link when they are missing.</summary>
        public override System.Windows.Forms.Form Host
        {
            get => base.Host;
            set
            {
                base.Host = value;
                EnsureProgramProperties();
            }
        }

        private static void EnsureProgramProperties()
        {
            try
            {
                OpenPmsDentalBusiness.Program program = PluginProgram.Find(PluginInfo.Name + ".dll");
                if (program != null)
                {
                    PluginProgram.EnsureDefaults(program.ProgramNum, WisprSettings.Defaults);
                }
            }
            catch (Exception e) when (!(e is OutOfMemoryException))
            {
                ErrorLog.Write(e); // the defaults are used; never stop the program's startup
            }
        }

        /// <summary>The program link's toolbar button (Setup > Program Links, the link's toolbar buttons).</summary>
        public override void LaunchToolbarButton(long patNum)
        {
            _launcher.Show(Host, patNum, ChartSupport.GetSelectedChartProcNums(_chartModule).FirstOrDefault());
        }

        public override bool HookAddCode(object sender, string hookName, params object[] parameters)
        {
            switch (hookName)
            {
                case "ContrChart.InitializeOnStartup_end":
                    // sender = ControlChart, parameters[0] = Pd.Patient (may be null)
                    if (sender is Control chart)
                    {
                        _chartModule = new WeakReference<Control>(chart);
                    }
                    break;
                case "ContrChart.gridProg_MouseUp_end":
                    // Raised from ControlChart.gridProg_MouseDown on a right-click, before the menu shows.
                    // parameters: menuProgRight (ContextMenuStrip), gridProg (GridOld), Pd.Patient
                    AddProgressNotesMenuItem(parameters);
                    break;
                case "FormProcEdit.FillControlsOnStartup_end":
                    // sender = FormProcEdit, parameters: _procedure, _procedureOld
                    AddProcEditNoteMenuItem(sender as Form, parameters);
                    break;
            }
            return false; // HookAddCode's return value is ignored by Plugins.HookAddCode.
        }

        public override void HookException(Exception e)
        {
            // PluginBase.HookException does nothing, so without this override the plug-in's failures would be silent.
            ErrorLog.Write(e);
            if (_hasShownError)
            {
                return;
            }
            _hasShownError = true;
            MessageBox.Show(Host, "The WisprNotes plug-in hit an error and skipped an action. Details were written to\r\n" + ErrorLog.PathForDisplay,
                "WisprNotes");
        }

        private void AddProgressNotesMenuItem(object[] parameters)
        {
            if (parameters == null || parameters.Length < 3 || !(parameters[0] is ContextMenuStrip menu) || !(parameters[1] is GridOld grid))
            {
                return;
            }
            Patient patient = parameters[2] as Patient;
            if (patient == null)
            {
                ChartSupport.ReplaceMenuItem(menu, MenuItemTag, null, null);
                return;
            }
            long patNum = patient.PatNum;
            ChartSupport.ReplaceMenuItem(menu, MenuItemTag, "Dictate note (Wispr Flow)...",
                (s, e) => _launcher.Show(grid.FindForm(), patNum, ChartSupport.GetSelectedProcNums(grid).FirstOrDefault()));
        }

        private void AddProcEditNoteMenuItem(Form form, object[] parameters)
        {
            if (form == null)
            {
                return;
            }
            Procedure procedure = parameters != null && parameters.Length > 0 ? parameters[0] as Procedure : null;
            // textNotes is an ODtextBox (a RichTextBox in OpenPmsDental.exe). Only the RichTextBox surface is used, so this plug-in does not
            // reference the program's exe.
            RichTextBox textNotes = form.Controls.Find("textNotes", true).OfType<RichTextBox>().FirstOrDefault();
            if (textNotes?.ContextMenuStrip == null)
            {
                return;
            }
            ChartSupport.ReplaceMenuItem(textNotes.ContextMenuStrip, MenuItemTag, "Dictate into note (Wispr Flow)...", (s, e) =>
            {
                if (textNotes.ReadOnly)
                {
                    MessageBox.Show(form, "This note is read-only (locked procedure or missing permission). Use Append instead.", PluginInfo.WindowTitle);
                    return;
                }
                string patientName = procedure == null ? "" : Patients.GetPat(procedure.PatNum)?.GetNameFL();
                using (InsertDictationForm insertForm = new InsertDictationForm(patientName, WisprSettings.Load().ExpandQuickPasteByDefault))
                {
                    if (insertForm.ShowDialog(form) != DialogResult.OK || insertForm.DictatedText.Length == 0)
                    {
                        return;
                    }
                    // Insert as plain text at the caret. FormProcEdit.textNotes_TextChanged clears any existing signature, and FormProcEdit
                    // itself saves the note, signature and history when the user clicks Save.
                    string insert = insertForm.DictatedText;
                    if (textNotes.SelectionStart > 0 && !textNotes.Text.Substring(0, textNotes.SelectionStart).EndsWith("\n", StringComparison.Ordinal))
                    {
                        insert = "\r\n" + insert;
                    }
                    textNotes.SelectedText = insert;
                    textNotes.Focus();
                }
            });
        }
    }
}
