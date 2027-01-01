// The Chart module as the program shows it, for an action that does something in it: in a window with the program's layout, with a main window whose dashboard is closed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	public static class ChartHost {
		private const BindingFlags FLAGS=BindingFlags.Static|BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private sealed class HostForm:FormODBase {
			public HostForm() {
				ClientSize=new Size(1420,840);
				InitializeLayoutManager();
			}
		}

		///<summary>The patient is selected in the Chart, then the action is done there.</summary>
		public static void InChart(long patNum,Action<ControlChart> action) {
			FieldInfo fieldInfoMain=typeof(FormOpenDental).GetField("_formOpenDentalSingleton",FLAGS)!;
			object? formOpenDentalBefore=fieldInfoMain.GetValue(null);
			object formOpenDental=RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
			using OpenPmsDental.UI.SplitContainer splitContainer=new OpenPmsDental.UI.SplitContainer { Panel2Collapsed=true };
			typeof(FormOpenDental).GetField("splitContainer",FLAGS)!.SetValue(formOpenDental,splitContainer);
			fieldInfoMain.SetValue(null,formOpenDental);//the Chart asks the main window whether its dashboard is shown
			try {
				using HostForm hostForm=new HostForm();
				LayoutManagerForms layoutManager=hostForm.GetLayoutManager();
				if(hostForm.PanelClient==null || hostForm.PanelBorders==null) {
					layoutManager.SetPanelClient(hostForm);
				}
				using ControlChart controlChart=new ControlChart { Bounds=new Rectangle(0,0,1400,800),Pd=new PatientData() };
				layoutManager.Add(controlChart,hostForm.PanelClient);
				foreach(Control control in GetAll(hostForm).Prepend(hostForm).ToList()) {
					_=control.Handle;//made as if it were shown
				}
				controlChart.InitializeOnStartup();
				controlChart.ModuleSelected(patNum);
				WindowParts.WaitForReads();
				action(controlChart);
			}
			finally {
				fieldInfoMain.SetValue(null,formOpenDentalBefore);
			}
		}

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => GetAll(x).Prepend(x));
		}
	}
}
