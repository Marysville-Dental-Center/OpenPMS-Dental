// PARITY-WEB (docs/specs/parity-web.md): the pictures of what is new: the questions before schedules and hardware are copied, an entry of the Audit Trail, Undo with something to undo, and Medical with the EHR features.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	public partial class ParityWebGallery {
		static partial void DrawNew(string folder,float scale,DocSampleData docSampleData,List<string> listSaved,List<string> listFailed) {
			string Name(string name) => name+"-"+(int)Math.Round(scale*100);
			Patient patient=Patients.GetPat(docSampleData.PatNumSelected);
			DocScreenshots.Save(folder,Name("new-chart-earlier-day"),listSaved,listFailed,() => ObservationsGallery.Draw(patient.PatNum,scale,null,null,DocScreenshots.SizeMain,actionBeforeCapture:controlChart => {
				TrackBar trackBar=(TrackBar)typeof(ControlChart).GetField("trackToothProcDates",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(controlChart)!;
				trackBar.Value=Math.Max(trackBar.Minimum,trackBar.Maximum-2);//before what is planned
			}));
			Prefs.UpdateBool(PrefName.ShowFeatureEhr,true);
			try {
				DocScreenshots.Save(folder,Name("new-medical-ehr"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient),scale));
			}
			finally {
				Prefs.UpdateBool(PrefName.ShowFeatureEhr,false);
			}
			if(DataCore.GetScalar("SELECT COUNT(*) FROM insverifyhist")=="0") {
				long defNumStatus=Defs.GetDefsForCategory(DefCat.InsuranceVerificationStatus,true).Select(x => x.DefNum).FirstOrDefault();
				long userNum=Userods.GetFirstOrDefault(x => !x.IsHidden).UserNum;
				foreach((long num,VerifyTypes verifyTypes,int days,string note) in new[] { (1L,VerifyTypes.PatientEnrollment,-400,"Called, covered since March."),(2L,VerifyTypes.InsuranceBenefit,-380,"Fluoride to age 18."),
					(1L,VerifyTypes.PatientEnrollment,-35,"") })
				{
					OpenPmsDentalBusiness.Crud.InsVerifyHistCrud.Insert(new InsVerifyHist { InsVerifyNum=num,VerifyType=verifyTypes,DateLastVerified=DateTime.Today.AddDays(days),VerifyUserNum=userNum,DefNum=defNumStatus,Note=note,
						SecurityHash="" });
				}
			}
			InsVerifyGridObject insVerifyGridObject=new InsVerifyGridObject { InsVerifyPat=new InsVerify { InsVerifyNum=1,PatientName="Example, Casey",CarrierName="Example Dental Benefits" },
				InsVerifyPlan=new InsVerify { InsVerifyNum=2 } };
			DocScreenshots.Save(folder,Name("new-verification-history"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormInsVerifyHistory(insVerifyGridObject),scale,form => {
				GridOD grid=(GridOD)typeof(FormInsVerifyHistory).GetField("gridMain",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!;
				for(int i=0;i<400 && grid.ListGridRows.Count==0;i++) {//it is read in the background
					DocScreenshots.Settle();
					System.Threading.Thread.Sleep(10);
				}
				DocScreenshots.Settle();
			}));
			if(PerioExams.Refresh(patient.PatNum).Count==0) {
				PerioExams.Insert(new PerioExam { PatNum=patient.PatNum,ExamDate=DateTime.Today,ProvNum=patient.PriProv,Note="" });
			}
			DocScreenshots.Save(folder,Name("new-perio-undo"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormPerio(patient),scale,form => {
				ContrPerio contrPerio=(ContrPerio)typeof(FormPerio).GetField("contrPerio",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!;
				foreach(int number in new[] { 3,2,4,3 }) {
					contrPerio.ButtonPressedNumber(number);
				}
				DocScreenshots.Settle();
			}));
			List<ConfirmMessageRow> listConfirmRows=new[] { ("Example, Casey",1L),("Sampleton, Alex",2L),("Sampleton, Robin",2L) }.Select((x,i) => new ConfirmMessageRow { Index=i,PatNum=i+1,Guarantor=x.Item2,Name=x.Item1,
				Address=x.Item2==1 ? "(555)555-0121" : "(555)555-0122",Patient=new Patient { FName=x.Item1.Split(' ')[1],Preferred="" },
				Appointment=new Appointment { AptNum=i+1,AptDateTime=new DateTime(2027,1,5,9,0,0).AddHours(i) } }).ToList();
			DocScreenshots.Save(folder,Name("new-confirm-texts"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormConfirmMessages(listConfirmRows,new List<string> { "Example, Jane" },isText:true,isGrouped:true),scale));
			DocScreenshots.Save(folder,Name("new-confirm-emails"),listSaved,listFailed,() => {
				foreach(ConfirmMessageRow confirmMessageRow in listConfirmRows) {
					confirmMessageRow.Address=confirmMessageRow.Patient.FName.ToLower()+"@example.com";
				}
				return FB3Gallery.DrawDialogAt(new FormConfirmMessages(listConfirmRows,new List<string>(),isText:false,isGrouped:false),scale);
			});
			foreach(bool isSample in new[] { false,true }) {
				DocScreenshots.Save(folder,Name(isSample ? "new-claim-form-sample" : "new-claim-form"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
					//the one form whose lines the program has itself: the others are printed on paper that has them. Not maximized, which is the size of the screen of whoever draws it
					new FormClaimFormEdit(ClaimForms.GetInternalClaims().First(x => x.Items.Any(y => y.ImageFileName==ClaimFormBackground.BuiltIn))) { WindowState=FormWindowState.Normal },scale,form => {
						((OpenPmsDental.UI.CheckBox)typeof(FormClaimFormEdit).GetField("checkSample",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!).Checked=isSample;
						form.Refresh();
						DocScreenshots.Settle();
					}));
			}
			foreach(long recallTypeNum in new[] { RecallTypes.ProphyType,RecallTypes.PerioType }) {
				if(!Recalls.GetList(patient.PatNum).Exists(x => x.RecallTypeNum==recallTypeNum)) {
					OpenPmsDentalBusiness.Crud.RecallCrud.Insert(new Recall { PatNum=patient.PatNum,RecallTypeNum=recallTypeNum,RecallInterval=new Interval(0,0,6,0),Note="" });
				}
			}
			DocScreenshots.Save(folder,Name("new-recalls-several"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormRecallsPat { PatNum=patient.PatNum },scale));
			DateTime monday=new DateTime(2027,1,4);
			List<SchedulePeriodRow> listRows=Enumerable.Range(0,10).SelectMany(x => new[] { 1L,2L }.Select(y => new SchedulePeriodRow { SchedDate=monday.AddDays(x+x/5*2),SchedType=ScheduleType.Provider,ProvNum=y,ProvAbbr=y==1 ? "DOC" : "HYG" }))
				.Where(x => x.ProvNum==1 || x.SchedDate>=monday.AddDays(7)).ToList();
			listRows.Add(new SchedulePeriodRow { SchedDate=monday.AddDays(9),SchedType=ScheduleType.Practice,Status=SchedStatus.Holiday });
			ScheduleScope scheduleScope=new ScheduleScope(new[] { 1L,2L },new long[0],0) { HasPracticeNotes=true };
			ScheduleCounts scheduleCountsCopy=ScheduleCounts.OfCopy(listRows,ScheduleCounts.GetDays(monday,monday.AddDays(4),monday.AddDays(7),null,ScheduleWeekView.WorkWeek),scheduleScope,isReplacing:true);
			ScheduleCounts scheduleCountsClear=ScheduleCounts.OfClear(listRows,monday.AddDays(7),monday.AddDays(11),ScheduleWeekView.WorkWeek,scheduleScope);
			List<(string name,string text,MessageBoxButtons buttons)> listMessages=new List<(string,string,MessageBoxButtons)> {
				("new-schedule-copy",scheduleCountsCopy.GetCopyText("1/4/2027 - 1/8/2027",monday.AddDays(7),null),MessageBoxButtons.YesNo),("new-schedule-clear",scheduleCountsClear.GetClearText(),MessageBoxButtons.YesNo),
				("new-recall-email",RecipientNames.GetQuestion("","Send an e-mail to these {0} patients?",Enumerable.Range(1,24).Select(x => ((long)x,"Sampleton, "+(char)('A'+x-1)+"lex")),
					"Left out, without a valid e-mail address ({0}):",new[] { (30L,"Example, Jane"),(31L,"Example, Sam") }),MessageBoxButtons.YesNo),
				("new-eform-missing",GetMissingText(),MessageBoxButtons.OK),
				("new-merge-insurances",OpenPmsDentalBusiness.Api.ApiPatientMerge.GetOrderQuestion("Example, Casey",new[] { "Example Dental Benefits","Sample Insurance" }),MessageBoxButtons.YesNo),
				("new-same-for-family","These family members kept their own address:\r\n\r\nSampleton, Alex\r\nSampleton, Robin",MessageBoxButtons.OK),
				("new-ortho-copy",OrthoHardwares.GetCopyQuestion(12,new DateTime(2026,12,1),isSelected:false),MessageBoxButtons.OKCancel),
				("new-eform-signatures",EFormSignatureRules.GetWarning(new[] { 1,2 }.Select(x => new EFormField { EFormFieldDefNum=x,FieldType=EnumEFormFieldType.SigBox,ReportableName="" }).ToList(),""),MessageBoxButtons.OK) };
			PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,scale);
			try {
				foreach((string name,string text,MessageBoxButtons buttons) in listMessages) {
					DocScreenshots.Save(folder,Name(name),listSaved,listFailed,() => {
						using FormUiMessageBox formUiMessageBox=new FormUiMessageBox(new UiMessageBoxRequest(text,"",buttons,MessageBoxIcon.None,MessageBoxDefaultButton.Button1));
						return ThemedMessageBoxGallery.Draw(formUiMessageBox);
					});
				}
			}
			finally {
				PlainLookCopy.SetFrameScaleForTest(typeof(UiMessageBox).Assembly,0);
			}
			AuditLine auditLine=new AuditLine { LogDateTime=new DateTime(2026,11,20,9,5,0),PermName=nameof(EnumPermType.PatientEdit),PatientText="12-Example, Casey",CompName="FRONTDESK1",
				LogText="Edited:\r\nPatient clinic changed from 'NORTH' to 'SOUTH'.\r\nPreferred name changed from '' to 'Cass'." };
			DocScreenshots.Save(folder,Name("new-audit-entry"),listSaved,listFailed,() => DrawTextWindow(AuditTrailGrid.GetEntryText("TableAudit",auditLine,"frontdesk"),scale));
			DocScreenshots.Save(folder,Name("new-diagnostics-requests"),listSaved,listFailed,() => DrawTextWindow(GetRequestsText(),scale));
		}

		///<summary>What is inside the frame, which is the one of Windows.</summary>
		private static Bitmap DrawTextWindow(string text,float scale) {
			using OpenPmsDental.MsgBoxCopyPaste msgBoxCopyPaste=new OpenPmsDental.MsgBoxCopyPaste(text) { ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-8000,0) };
			msgBoxCopyPaste.Show();
			if(scale!=1f) {
				msgBoxCopyPaste.Scale(new SizeF(scale,scale));
				GridStyleGallery.ScaleFontsAsWindowsDoes(msgBoxCopyPaste,scale);
			}
			DocScreenshots.Settle();
			using Bitmap bitmap=new Bitmap(msgBoxCopyPaste.Width,msgBoxCopyPaste.Height);
			msgBoxCopyPaste.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
			Point pointClient=msgBoxCopyPaste.PointToScreen(Point.Empty);
			return bitmap.Clone(new Rectangle(pointClient.X-msgBoxCopyPaste.Left,pointClient.Y-msgBoxCopyPaste.Top,msgBoxCopyPaste.ClientSize.Width,msgBoxCopyPaste.ClientSize.Height),bitmap.PixelFormat);
		}

		///<summary>The section of Diagnostics, as five requests would leave it.</summary>
		private static string GetRequestsText() {
			return "Requests to the OpenPMS API (the last "+OpenPmsDentalBusiness.Api.ApiRequestLog.COUNT_MAX+", the newest first)\r\n"+string.Join("\r\n",new[] { ("09:05:12.480","getChartModule","200, 84 ms"),
				("09:05:11.902","listAppointments","200, 41 ms"),("09:04:58.117","updatePatient","412, 23 ms"),("09:04:31.655","getFamilyModule","no answer, 20,004 ms"),("09:04:30.020","listTaskLists","200, 12 ms") }
				.Select(x => "2026-11-20 "+x.Item1+" "+x.Item2+": "+x.Item3));
		}

		private static string GetMissingText() {
			EFormField Make(string label) => new EFormField { FieldType=EnumEFormFieldType.TextField,ValueLabel=label,ValueString="",DbLink="",IsRequired=true };
			EFormField eFormFieldBreak=new EFormField { FieldType=EnumEFormFieldType.PageBreak,ValueLabel="",ValueString="",DbLink="" };
			return EForms.ValidateRequired(new EForm { ListEFormFields=new List<EFormField> { Make("Emergency contact"),Make("Emergency contact's phone"),eFormFieldBreak,
				Make("Are you under a physician's care now?") } },isMedNoneChecked:false).ErrorMsg;
		}
	}
}
