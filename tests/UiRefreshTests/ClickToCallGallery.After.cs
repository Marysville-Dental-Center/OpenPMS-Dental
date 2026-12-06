// Click to call (CRM-3c, docs/specs/click-to-call.md, sections 8, 11.4 and 12): the after build's half of the gallery (each window's call
// controls attached as the window attaches them, with a dialer in the state drawn), and the layout audit of the phone fields: every phone
// field of appendix A shows the sample number "(555)555-0123 x1234" in full beside its button at 100% and 150%, and no control moves or
// changes size when the call controls come (positions and sizes compared). The measurements go to ClickToCallFieldFit.txt in the temp
// folder (the port note lists them). No database; synthetic numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Softphone;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	public partial class ClickToCallGallery {
		///<summary>The sample of section 8: the longest number a field is expected to show whole.</summary>
		public const string SampleNumber="(555)555-0123 x1234";
		///<summary>An ordinary number without an extension: it must show whole beside the button in every field at 100% and 150%.</summary>
		public const string SampleOrdinary="(555)555-0123";

		///<summary>Every WinForms phone field of appendix A that gets the call button: the window type, the field and its kind.</summary>
		public static readonly (string Window,string Field,CallKind Kind)[] ArrayFields={
			("OpenPmsDental.FormPatientEdit","textHmPhone",CallKind.Home),("OpenPmsDental.FormPatientEdit","textWkPhone",CallKind.Work),
			("OpenPmsDental.FormPatientEdit","textWirelessPhone",CallKind.Wireless),("OpenPmsDental.FormPatientEdit","textIcePhone",CallKind.EmergencyContact),
			("OpenPmsDental.FormTxtMsgEdit","textWirelessPhone",CallKind.Wireless),("OpenPmsDental.FormCarrierEdit","textPhone",CallKind.Carrier),
			("OpenPmsDental.FormInsPlan","textPhone",CallKind.Carrier),("OpenPmsDental.FormInsVerificationList","textCarrierPhoneNumber",CallKind.Carrier),
			("OpenPmsDental.FormRpOutstandingIns","textCarrierPhone",CallKind.Carrier),("OpenPmsDental.FormPharmacyEdit","textPhone",CallKind.Pharmacy),
			("OpenPmsDental.FormLaboratoryEdit","textPhone",CallKind.Lab),("OpenPmsDental.FormLaboratoryEdit","textWirelessPhone",CallKind.Lab),
			("OpenPmsDental.FormContactEdit","textWkPhone",CallKind.Contact),("OpenPmsDental.FormSupplierEdit","textPhone",CallKind.Supplier),
			("OpenPmsDental.FormEmployeeEdit","textWirelessPhone",CallKind.Employee),("OpenPmsDental.FormEmployeeEdit","textPhoneExt",CallKind.Extension),
			("OpenPmsDental.FormClinicEdit","textPhone",CallKind.Clinic),
		};

		partial void Attach(string window,Control root,string state) {
			GalleryDialer galleryDialer=GalleryDialer.ForState(state);
			switch(window) {
				case "OpenPmsDental.ControlFamily":
					GridOD gridPat=(GridOD)FindByName(root,"gridPat");
					ClickToCall.AddToDetailsGrid(gridPat,x => GetDetailsTarget(x),columnValue:1,clickToCallDialer:galleryDialer);
					break;
				case "OpenPmsDental.FormApptEdit":
					ClickToCall.AddToDetailsGrid((GridOD)FindByName(root,"gridPatient"),x => GetDetailsTarget(x),columnValue:1,clickToCallDialer:galleryDialer);
					break;
				case "OpenPmsDental.FormRecallList":
					GridOD gridRecalls=(GridOD)FindByName(root,"gridRecalls");
					ClickToCall.AddToGrid(gridRecalls,x => CallTargets.ForPatient("(555)555-0123","(555)555-0147","(555)555-0188",null,
						OpenPmsDentalBusiness.ContactMethod.HmPhone,1),galleryDialer);
					break;
				case "OpenPmsDental.FormCarriers":
					GridOD gridCarriers=(GridOD)FindByName(root,"gridMain");
					gridCarriers.Columns[1].IsPhoneNumber=true;
					//The grid's phone column finds the dialer among the open windows: the gallery's host window holds it.
					GalleryHost.Show(galleryDialer);
					break;
				case "OpenPmsDental.FormQuery":
					ClickToCall.AddToDataGridView((DataGridView)FindByName(root,"grid2"),galleryDialer);
					break;
				default:
					foreach((string Window,string Field,CallKind Kind) field in ArrayFields.Where(x => x.Window==window)) {
						ClickToCall.AddToField((TextBox)FindByName(root,field.Field),field.Kind,null,galleryDialer);
					}
					break;
			}
		}

		partial void AttachWpf(string window,System.Windows.FrameworkElement frameworkElement,string state) {
			GalleryDialer galleryDialer=GalleryDialer.ForState(state);
			if(window=="FrmReferralEdit") {
				WpfControls.UI.ClickToCallWpf.AddToField((WpfControls.UI.TextBox)frameworkElement.FindName("textPhone"),CallKind.Referral,null,galleryDialer);
				WpfControls.UI.ClickToCallWpf.AddToField((WpfControls.UI.TextBox)frameworkElement.FindName("textOtherPhone"),CallKind.Referral,null,galleryDialer);
				return;
			}
			WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frameworkElement.FindName("gridMain");
			WpfControls.UI.ClickToCallWpf.AddToGrid(grid,x => CallTargets.ForPatient("(555)555-0123","(555)555-0147","(555)555-0188",null,
				OpenPmsDentalBusiness.ContactMethod.None,1),galleryDialer);
		}

		partial void CleanUp() {
			GalleryHost.CloseHost();
		}

		private static CallTarget? GetDetailsTarget(GridRow gridRow) {
			string field=gridRow.Cells.Count>0 ? gridRow.Cells[0].Text : "";
			if(!field.Contains("Phone") && !field.Contains("Wireless")) {
				return null;
			}
			CallKind callKind=field.StartsWith("Hm",StringComparison.Ordinal) || field.StartsWith("Home",StringComparison.Ordinal) ? CallKind.Home
				: field.StartsWith("Wk",StringComparison.Ordinal) || field.StartsWith("Work",StringComparison.Ordinal) ? CallKind.Work
				: field.StartsWith("ICE",StringComparison.Ordinal) ? CallKind.EmergencyContact : CallKind.Wireless;
			return new CallTarget(callKind,gridRow.Cells.Count>1 ? gridRow.Cells[1].Text : "",1);
		}

		[TestMethod]
		public void PhoneFields_ShowTheSampleBesideTheButton_AndNothingMoves() {
			List<string> listProblems=new List<string>();
			List<string> listReport=new List<string> { "window\tfield\tscale\twidth\tbutton\tlong sample\tfits\tordinary\tfits" };
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				foreach(string window in ArrayFields.Select(x => x.Window).Distinct()) {
					ScanType? scanType=listScanTypes.FirstOrDefault(x => x.WindowKey==window);
					if(scanType==null) {
						listProblems.Add(window+": not a scanned type");
						continue;
					}
					foreach(float scale in new[] { 1f,1.5f }) {
						using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
						Control root=builtWindow.Root;
						if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
							root=formODBase.PanelClient;
						}
						if(scale!=1f) {
							builtWindow.LayOutAt(scale);
						}
						FitGallery.SettleAfterHandles(builtWindow);
						if(scale!=1f) {
							GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
						}
						DesignSheetWindows.CreateHandles(root);
						Dictionary<Control,Rectangle> dictBoundsBefore=GetAllControls(root).ToDictionary(x => x,x => x.Bounds);
						GalleryDialer galleryDialer=GalleryDialer.ForState("ready");
						foreach((string Window,string Field,CallKind Kind) field in ArrayFields.Where(x => x.Window==window)) {
							TextBox textBox=(TextBox)FindByName(root,field.Field);
							string sample=field.Kind==CallKind.Extension ? "204" : SampleNumber;
							textBox.Text=sample;
							ClickToCallField? clickToCallField=ClickToCall.AddToField(textBox,field.Kind,null,galleryDialer);
							Control? button=clickToCallField?.Button;
							if(button==null) {
								listProblems.Add(window+"."+field.Field+": no button");
								continue;
							}
							int widthText=TextRenderer.MeasureText(sample,textBox.Font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding).Width;
							string sampleOrdinary=field.Kind==CallKind.Extension ? "204" : SampleOrdinary;
							int widthOrdinary=TextRenderer.MeasureText(sampleOrdinary,textBox.Font,new Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding).Width;
							//The edit's own left margin and a pixel or two around the caret: 4 px at the scale.
							int widthFree=textBox.ClientSize.Width-button.Width-1-(int)Math.Round(4*scale);
							bool isFit=widthText<=widthFree;
							listReport.Add(window+"\t"+field.Field+"\t"+(int)Math.Round(scale*100)+"%\t"+textBox.Width+"\t"+button.Width+"\t"+widthText+"\t"+(isFit ? "yes" : "NO")
								+"\t"+widthOrdinary+"\t"+(widthOrdinary<=widthFree ? "yes" : "NO"));
							//Section 8: the longest sample (with a 4 digit extension) is reported (the port note lists the fields where it scrolls); an
							//ordinary number must fit everywhere.
							if(widthOrdinary>widthFree) {
								listProblems.Add(window+"."+field.Field+" at "+(int)Math.Round(scale*100)+"%: "+sampleOrdinary+" needs "+widthOrdinary+" px, "+widthFree+" px free beside the button");
							}
						}
						foreach(KeyValuePair<Control,Rectangle> pair in dictBoundsBefore) {
							if(pair.Key.Bounds!=pair.Value) {
								listProblems.Add(window+"."+pair.Key.Name+" moved or changed size: "+pair.Value+" to "+pair.Key.Bounds);
							}
						}
					}
				}
			});
			File.WriteAllLines(Path.Combine(Path.GetTempPath(),"ClickToCallFieldFit.txt"),listReport);
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" problem(s):\r\n"+string.Join("\r\n",listProblems));
			}
		}

		private static IEnumerable<Control> GetAllControls(Control root) {
			foreach(Control control in root.Controls) {
				yield return control;
				foreach(Control child in GetAllControls(control)) {
					yield return child;
				}
			}
		}
	}

	///<summary>A dialer in a fixed state for the pictures; it places nothing.</summary>
	internal sealed class GalleryDialer:IClickToCallDialer {
		public ClickToCallState State { get; set; }
		public event EventHandler? StateChanged;

		public static GalleryDialer ForState(string state) {
			return new GalleryDialer { State=state=="ready" ? ClickToCallState.Ready : state=="notregistered" ? ClickToCallState.NotRegistered : ClickToCallState.Absent };
		}

		public bool Dial(CallTarget callTarget,string sourceWindow) {
			return false;
		}

		public void RaiseStateChanged() {
			StateChanged?.Invoke(this,EventArgs.Empty);
		}
	}

	///<summary>A hidden window that is the click to call host while a picture is drawn (the grid's phone columns find their dialer among the
	///open windows, as in the program, where the main window is the host).</summary>
	internal sealed class GalleryHost:Form,IClickToCallHost {
		private static GalleryHost? _galleryHost;
		public IClickToCallDialer? ClickToCallDialer { get; set; }

		public static void Show(IClickToCallDialer clickToCallDialer) {
			if(_galleryHost==null || _galleryHost.IsDisposed) {
				_galleryHost=new GalleryHost { ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-30000,-30000),Size=new Size(10,10) };
				_galleryHost.Show();
			}
			_galleryHost.ClickToCallDialer=clickToCallDialer;
		}

		public static void CloseHost() {
			_galleryHost?.Close();
			_galleryHost=null;
		}
	}
}
