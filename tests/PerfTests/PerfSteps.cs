// The steps of a measurement, each what one click of staff runs: the module bar's button, the patient chosen, the day buttons of the schedule,
// an appointment clicked and opened, a mount or a picture chosen, and the program's two timers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using WindowChecksTests.InProc;
using WpfControls.UI;

namespace PerfTests {
	internal static class PerfSteps {
		///<summary>name is "action" or "action:argument". Returns the ms the click's own handler took on the window's thread (for a window it opens,
		///the ms until the window is there).</summary>
		internal static double Run(string name,Ui ui,ref IntPtr hwndOpened) {
			string action=name.Split(':')[0];
			string argument=name.Contains(':') ? name.Substring(name.IndexOf(':')+1) : "";
			switch(action) {
				case "module":
					return Time(ui,() => ClickModule(Enum.Parse<EnumModuleType>(argument)));
				case "modules"://one after another, without waiting for the first
					return Time(ui,() => {
						foreach(string module in argument.Split(',')) {
							ClickModule(Enum.Parse<EnumModuleType>(module));
						}
					});
				case "patient":
					long patNum=long.Parse(argument,CultureInfo.InvariantCulture);
					return Time(ui,() => Ui.Call(ui.FormMain,"TrySetPatient",patNum));
				case "selectwindow"://the window with its first list
					return OpenWindow(ui,"Select Patient",() => Ui.Call(ui.FormMain,"toolButPatient_Click"),ref hwndOpened);
				case "typename"://one letter after another, as someone types
					IntPtr hwnd=hwndOpened;
					return Time(ui,() => {
						WpfControls.UI.TextBox textLName=(WpfControls.UI.TextBox)Ui.GetField(GetFrmOnThread(hwnd),"textLName");
						textLName.Text+=argument;
					});
				case "closewindow":
					double msClose=0;
					Stopwatch stopwatch=Stopwatch.StartNew();
					ui.Close(hwndOpened);
					msClose=stopwatch.Elapsed.TotalMilliseconds;
					hwndOpened=IntPtr.Zero;
					return msClose;
				case "day"://the arrow buttons of the schedule: days from today
					return Time(ui,() => ControlAppt_.ModuleSelected(DateTime.Today.AddDays(int.Parse(argument,CultureInfo.InvariantCulture))));
				case "week":
					return Time(ui,() => Ui.Call(ControlAppt_,"SetWeeklyView",argument=="1",false));
				case "clickappt"://the n-th appointment of the day shown
					return Time(ui,() => {
						Appointment appointment=GetAppt(int.Parse(argument,CultureInfo.InvariantCulture));
						ControlApptPanel controlApptPanel=ApptPanel;
						long aptNumOld=controlApptPanel.SelectedAptNum;
						controlApptPanel.SelectedAptNum=appointment.AptNum;
						Ui.Call(ControlAppt_,"contrApptPanel_SelectedApptChanged",controlApptPanel,new ApptSelectedChangedEventArgs {
							AptNumNew=appointment.AptNum,AptNumOld=aptNumOld,PatNumNew=appointment.PatNum });
					});
				case "openappt":
					return OpenWindow(ui,"Edit Appointment",() => {
						Appointment appointment=Appointments.GetOneApt(ApptPanel.SelectedAptNum);//as the panel's double click: it raises the event with the appointment read again
						Ui.Call(ControlAppt_,"contrApptPanel_ApptDoubleClicked",ApptPanel,new ApptEventArgs { Appt=appointment });
					},ref hwndOpened);
				case "mount":
					return Time(ui,() => ControlImages_.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Mount,long.Parse(argument,CultureInfo.InvariantCulture))));
				case "document":
					return Time(ui,() => ControlImages_.SelectTreeNode1(new NodeTypeAndKey(EnumImageNodeType.Document,long.Parse(argument,CultureInfo.InvariantCulture))));
				case "minutetick":
					return Time(ui,() => Ui.Call(ui.FormMain,"timerTimeIndic_Tick",null,EventArgs.Empty));
				case "signaltick":
					return Time(ui,() => Ui.Call(ui.FormMain,"timerSignals_Tick",null,EventArgs.Empty));
				default:
					throw new ArgumentException("Unknown step "+name);
			}
		}

		///<summary>Whether pictures of the Images module, its list or the Chart's strip are still on their way (SPEED step 3). By name: a build from before (OPMS_PERF_PROGRAM) has no
		///such loader.</summary>
		internal static bool IsLoadingPictures() {
			return GetDisplays(ControlImages_).Any(x => IsLoading(x,"_pictureLoader")) || IsLoading(Ui.GetField(ControlImages_,"imageSelector"),"_pictureLoader")
				|| IsLoading(InProcChecks.MainField<ControlChart>("controlChart"),"_pictureLoaderThumbnails");
		}

		private static bool IsLoading(object owner,string nameLoader) {
			object loader=owner.GetType().GetField(nameLoader,BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(owner);
			return loader!=null && (bool)loader.GetType().GetProperty("IsLoading").GetValue(loader);
		}

		private static IEnumerable<ControlImageDisplay> GetDisplays(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => x is ControlImageDisplay controlImageDisplay ? new[] { controlImageDisplay } : GetDisplays(x));
		}

		private static ControlAppt ControlAppt_ {
			get { return InProcChecks.MainField<ControlAppt>("controlAppt"); }
		}

		private static ControlApptPanel ApptPanel {
			get { return (ControlApptPanel)Ui.GetField(ControlAppt_,"contrApptPanel"); }
		}

		private static ControlImages ControlImages_ {
			get { return InProcChecks.MainField<ControlImages>("controlImages"); }
		}

		///<summary>The n-th appointment of the day on the screen, from the rows the schedule holds (no query).</summary>
		private static Appointment GetAppt(int index) {
			DateTime date=ApptPanel.DateSelected;
			System.Data.DataTable table=ApptPanel.TableAppointments;
			long aptNum=table.Rows.Cast<System.Data.DataRow>().Where(x => Convert.ToDateTime(x["AptDateTime"],CultureInfo.CurrentCulture).Date==date.Date)
				.Select(x => Convert.ToInt64(x["AptNum"],CultureInfo.InvariantCulture)).OrderBy(x => x).ElementAt(index);
			long patNum=table.Rows.Cast<System.Data.DataRow>().Where(x => Convert.ToInt64(x["AptNum"],CultureInfo.InvariantCulture)==aptNum)
				.Select(x => Convert.ToInt64(x["PatNum"],CultureInfo.InvariantCulture)).First();
			return new Appointment { AptNum=aptNum,PatNum=patNum };
		}

		private static object GetFrmOnThread(IntPtr hwnd) {
			Control control=Control.FromHandle(hwnd);
			return control!=null ? (object)Ui.GetFrmOnThread(control) : System.Windows.Interop.HwndSource.FromHwnd(hwnd)?.RootVisual;
		}

		private static double Time(Ui ui,Action action) {
			return ui.Invoke(() => {
				Stopwatch stopwatch=Stopwatch.StartNew();
				action();
				return stopwatch.Elapsed.TotalMilliseconds;
			},180000);
		}

		private static double OpenWindow(Ui ui,string description,Action action,ref IntPtr hwndOpened) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			List<IntPtr> listBefore=ui.GetWindows();
			stopwatch.Restart();
			Ui.Posted posted=ui.Post(description,action);
			while(stopwatch.Elapsed.TotalSeconds<60) {
				//Answered on the window's thread, so only once the new window's own loop runs.
				IntPtr hwnd=ui.GetWindows().FirstOrDefault(x => !listBefore.Contains(x));
				if(hwnd!=IntPtr.Zero) {
					hwndOpened=hwnd;
					return stopwatch.Elapsed.TotalMilliseconds;
				}
				if(posted.Exception!=null) {
					break;
				}
				Thread.Sleep(5);
			}
			throw new InvalidOperationException(description+": no window opened"+(posted.Exception==null ? "" : ": "+posted.Exception));
		}

		///<summary>As InProcChecks.GoToModule presses the button, without its waiting.</summary>
		private static void ClickModule(EnumModuleType enumModuleType) {
			ModuleBar moduleBar=InProcChecks.MainField<ModuleBar>("moduleBar");
			List<ModuleBarButton> listButtons=(List<ModuleBarButton>)Ui.GetField(moduleBar,"_listButtons");
			int index=listButtons.FindIndex(x => x.ModuleType==enumModuleType);
			Ui.SetField(moduleBar,"_selectedIndexPrevious",Ui.GetField(moduleBar,"_selectedIndex"));
			Ui.SetField(moduleBar,"_selectedIndex",index);
			moduleBar.Invalidate();
			Ui.Call(moduleBar,"OnButtonClicked",listButtons[index],false);
		}
	}
}
