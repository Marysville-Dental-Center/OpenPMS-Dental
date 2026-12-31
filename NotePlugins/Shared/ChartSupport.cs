// Note plug-ins: the Chart module's menus and selection, and the one note window per plug-in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace NotePlugins
{
    /// <summary>What both plug-ins do with the Chart module and the program's menus, so each plug-in's Plugin class only wires its own entries.</summary>
    internal static class ChartSupport
    {
        /// <summary>Replaces the item tagged menuTag in menu (a ContextMenuStrip, as the program's menus are on .NET 10) with a new one, appended
        /// at the end: ODtextBox addresses its own items by fixed index, and the Chart's right-click hook fires on every right mouse-down.
        /// Returns the new item, or null when text is null (the old item is only removed).</summary>
        public static ToolStripMenuItem ReplaceMenuItem(ContextMenuStrip menu, string menuTag, string text, EventHandler onClick)
        {
            if (menu == null)
            {
                return null;
            }
            foreach (ToolStripItem old in menu.Items.Cast<ToolStripItem>().Where(x => (x.Tag as string) == menuTag).ToList())
            {
                menu.Items.Remove(old);
                old.Dispose();
            }
            if (text == null)
            {
                return null;
            }
            ToolStripMenuItem item = new ToolStripMenuItem(text) { Tag = menuTag };
            item.Click += onClick;
            menu.Items.Add(item);
            return item;
        }

        /// <summary>The progress-notes grid rows carry the ChartModules.GetProgNotes DataRow in Tag; procedure rows have a non-zero ProcNum.</summary>
        public static List<long> GetSelectedProcNums(GridOld grid)
        {
            List<long> list = new List<long>();
            if (grid == null)
            {
                return list;
            }
            foreach (GridRow row in grid.SelectedGridRows)
            {
                if (!(row.Tag is DataRow dataRow) || !dataRow.Table.Columns.Contains("ProcNum"))
                {
                    continue;
                }
                if (long.TryParse(Convert.ToString(dataRow["ProcNum"], System.Globalization.CultureInfo.InvariantCulture), out long procNum) && procNum > 0)
                {
                    list.Add(procNum);
                }
            }
            return list;
        }

        /// <summary>The selected procedures of the Chart module's progress notes grid, from the chart control the plug-in captured.</summary>
        public static List<long> GetSelectedChartProcNums(WeakReference<Control> chartModule)
        {
            if (chartModule == null || !chartModule.TryGetTarget(out Control chart) || chart.IsDisposed || !chart.Visible)
            {
                return new List<long>();
            }
            return GetSelectedProcNums(chart.Controls.Find("gridProg", true).OfType<GridOld>().FirstOrDefault());
        }
    }

    /// <summary>Opens a plug-in's note window, at most one at a time (two would both want the microphone and the dictation hotkey). One
    /// instance per plug-in, held by its Plugin.</summary>
    internal sealed class NoteLauncher
    {
        private readonly Func<Patient, INotePanel> _makePanel;
        private readonly Func<NoteFormOptions> _getOptions;
        private NoteForm _form;

        /// <param name="makePanel">Makes the panel for a new window, or null for none.</param>
        /// <param name="getOptions">The window's choices, read when a window opens (from the plug-in's settings).</param>
        public NoteLauncher(Func<Patient, INotePanel> makePanel, Func<NoteFormOptions> getOptions)
        {
            _makePanel = makePanel;
            _getOptions = getOptions;
        }

        public void Show(IWin32Window owner, long patNum, long procNum)
        {
            if (patNum == 0)
            {
                MessageBox.Show(owner, "Select a patient first.", PluginInfo.WindowTitle);
                return;
            }
            Patient patient = Patients.GetPat(patNum);
            if (patient == null)
            {
                MessageBox.Show(owner, "Patient not found.", PluginInfo.WindowTitle);
                return;
            }
            if (_form != null && !_form.IsDisposed)
            {
                if (_form.WindowState == FormWindowState.Minimized)
                {
                    _form.WindowState = FormWindowState.Normal;
                }
                _form.Activate();
                if (_form.PatNum != patNum)
                {
                    MessageBox.Show(_form, "Finish or close this patient's note first.", PluginInfo.WindowTitle);
                }
                return;
            }
            // Not modal, so the chart can be used meanwhile (a visit can be recorded). The window keeps its own patient.
            NoteForm form = new NoteForm(patient, procNum, _makePanel?.Invoke(patient), _getOptions?.Invoke());
            form.FormClosed += (s, e) =>
            {
                if (form.IsSaved)
                {
                    // Refresh the chart's progress notes grid (FormOpenDental handles GlobalFormOpenDental.EventRefreshCurrentModule).
                    GlobalFormOpenDental.RefreshCurrentModule(isClinicRefresh: false);
                }
            };
            _form = form;
            form.Show();
        }
    }
}
