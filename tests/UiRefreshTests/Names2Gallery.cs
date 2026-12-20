// NAMES-2 (docs/specs/record-names-2.md, section 8; G-NAMES2): names in place of numbers where staff look, drawn at 100% and 150% on
// DocScreenshots' fictional practice in a scratch database.
// - edit-task, edit-task-note: a task and its note that mention the patient and a claim ("patient #N", "claim #N" stored): before, the stored
//   words; after, the names (Edit Task's choice A).
// - task-history: the copy's "This task was copied from task #N".
// - adjustment-picker: the family member's first name in place of PatNum. etrans-edit: the claim's name beside its number.
// - task-attachment: the attached image by its date in place of DocNum. ehr-measure-events: the patient's name beside PatNum.
// The ERA windows need an 835 and the CRM contact window a connected desktop (WPF): not drawn here. The same file runs on the tree before
// NAMES-2 for the before pictures. Opt-in: OPMS_NAMES2_GALLERY names the folder, OPMS_NAMES2_SIDE is before or after (default after). Files
// <side>/<name>-<100|150>.png.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class Names2Gallery {
		public const string VARIABLE_FOLDER="OPMS_NAMES2_GALLERY";
		public const string VARIABLE_SIDE="OPMS_NAMES2_SIDE";

		[TestMethod]
		public void Gallery_Names2_Windows_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder, "+VARIABLE_SIDE+" before or after.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			string folderSide=Path.Combine(folder,Environment.GetEnvironmentVariable(VARIABLE_SIDE)=="before" ? "before" : "after");
			Directory.CreateDirectory(folderSide);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					Patient patient=Patients.GetPat(patNum);
					long claimNum=InsertClaim(patient);
					(Task task,TaskNote taskNote,long taskNumCopied)=InsertTask(patient,claimNum);
					Adjustments.Insert(new Adjustment { PatNum=patNum,AdjAmt=-20,AdjDate=new DateTime(2026,12,1),ProcDate=new DateTime(2026,12,1),
						AdjType=Defs.GetDefsForCategory(DefCat.AdjTypes,true).First().DefNum,ProvNum=patient.PriProv,AdjNote="Courtesy" });
					long etransMessageTextNum=EtransMessageTexts.Insert(new EtransMessageText { MessageText="ISA*00*..." });
					Etrans etrans=new Etrans { ClaimNum=claimNum,PatNum=patNum,DateTimeTrans=new DateTime(2026,12,2,9,30,0),Etype=EtransType.ClaimSent,
						EtransMessageTextNum=etransMessageTextNum,BatchNumber=12,TransSetNum=1 };
					Etranss.Insert(etrans);
					Document document=new Document { PatNum=patNum,Description="Bitewing",DateCreated=new DateTime(2026,12,1,10,4,0),FileName="bitewing.jpg",
						DocCategory=Defs.GetDefsForCategory(DefCat.ImageCats,true).First().DefNum };
					Documents.Insert(document);
					TaskAttachment taskAttachment=new TaskAttachment { TaskNum=task.TaskNum,DocNum=document.DocNum,Description="Bitewing" };
					TaskAttachments.Insert(taskAttachment);
					EhrMeasureEvents.Insert(new EhrMeasureEvent { PatNum=patNum,EventType=EhrMeasureEventType.EducationProvided,
						DateTEvent=new DateTime(DateTime.Today.Year,6,1,10,0,0),MoreInfo="Brushing" });
					List<Adjustment> listAdjustments=Adjustments.Refresh(patNum).ToList();
					foreach(float scale in new[] { 1f,1.5f }) {
						string suffix="-"+(int)Math.Round(scale*100);
						DocScreenshots.Save(folderSide,"edit-task"+suffix,listSaved,listFailed,
							() => FB3Gallery.DrawDialogAt(new FormTaskEdit(Tasks.GetOne(task.TaskNum)),scale));
						DocScreenshots.Save(folderSide,"edit-task-note"+suffix,listSaved,listFailed,
							() => FB3Gallery.DrawDialogAt(new FormTaskNoteEdit { TaskNoteCur=taskNote.Copy() },scale));
						DocScreenshots.Save(folderSide,"task-history"+suffix,listSaved,listFailed,
							() => FB3Gallery.DrawDialogAt(new FormTaskHist { TaskNum=taskNumCopied },scale));
						DocScreenshots.Save(folderSide,"adjustment-picker"+suffix,listSaved,listFailed,
							() => FB3Gallery.DrawDialogAt(new FormAdjustmentPicker(patNum,listAdjustments:listAdjustments),scale));
						DocScreenshots.Save(folderSide,"etrans-edit"+suffix,listSaved,listFailed,
							() => FB3Gallery.DrawDialogAt(new FormEtransEdit { EtransCur=Etranss.GetEtrans(etrans.EtransNum) },scale));
						DocScreenshots.Save(folderSide,"task-attachment"+suffix,listSaved,listFailed,
							() => FB3Gallery.DrawDialogAt(new FormTaskAttachmentEdit(task) { TaskAttachmentCur=taskAttachment },scale));
						DocScreenshots.Save(folderSide,"ehr-measure-events"+suffix,listSaved,listFailed,
							() => FB3Gallery.DrawDialogAt(new FormEhrMeasureEvents(),scale));
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception ex) {
					Console.WriteLine("The scratch database was not dropped ("+ex.GetType().Name+"); drop docs_screens_* by hand.");
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(14,listSaved.Count);
		}

		///<summary>A task on a front desk list about the patient's claim, with a note, and its copy whose history says it was copied.</summary>
		private static (Task task,TaskNote taskNote,long taskNumCopied) InsertTask(Patient patient,long claimNum) {
			long taskListNum=TaskLists.Insert(new TaskList { Descript="Front desk",DateTimeEntry=new DateTime(2026,12,1) });
			string claim=RecordReference("claim",claimNum);
			Task task=new Task { TaskListNum=taskListNum,DateTimeEntry=new DateTime(2026,12,2,9,0,0),UserNum=Security.CurUser?.UserNum??1,
				ObjectType=TaskObjectType.Patient,KeyNum=patient.PatNum,TaskStatus=TaskStatusEnum.New,
				Descript="Call "+RecordReference("patient",patient.PatNum)+" about "+claim+": the payer asked for the X-rays." };
			Tasks.Insert(task);
			TaskNote taskNote=new TaskNote { TaskNum=task.TaskNum,UserNum=task.UserNum,DateTimeNote=new DateTime(2026,12,2,9,45,0),
				Note="Sent the bitewing for "+claim+"." };
			TaskNotes.Insert(taskNote);
			Task taskCopy=task.Copy();
			taskCopy.Descript=task.Descript;
			Tasks.Insert(taskCopy);
			TaskHist taskHist=new TaskHist(taskCopy);
			taskHist.UserNumHist=task.UserNum;
			taskHist.Descript="This task was copied from "+RecordReference("task",task.TaskNum)+" in task list Front desk";
			TaskHists.Insert(taskHist);
			return (task,taskNote,taskCopy.TaskNum);
		}

		///<summary>The stored reference "<kind> #<number>" (written by hand so the file builds on the tree before NAMES-2 too).</summary>
		private static string RecordReference(string word,long num) {
			return word+" #"+num.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>A primary claim, sent, for the patient's last completed procedure.</summary>
		private static long InsertClaim(Patient patient) {
			Procedure procedure=Procedures.Refresh(patient.PatNum).FindAll(x => x.ProcStatus==ProcStat.C).OrderByDescending(x => x.ProcDate).First();
			InsSub insSub=InsSubs.GetOne(PatPlans.Refresh(patient.PatNum)[0].InsSubNum);
			Claim claim=new Claim {
				PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,PatRelat=Relat.Self,ClaimType="P",ClaimStatus="S",
				DateService=procedure.ProcDate,DateSent=procedure.ProcDate.AddDays(1),ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum,
				ClaimFee=procedure.ProcFee,ClaimForm=PrefC.GetLong(PrefName.DefaultClaimForm),
			};
			Claims.Insert(claim);
			ClaimProcs.Insert(new ClaimProc {
				ClaimNum=claim.ClaimNum,ProcNum=procedure.ProcNum,PatNum=patient.PatNum,PlanNum=insSub.PlanNum,InsSubNum=insSub.InsSubNum,
				ProvNum=procedure.ProvNum,Status=ClaimProcStatus.NotReceived,FeeBilled=procedure.ProcFee,InsPayEst=Math.Round(procedure.ProcFee*0.8,2),
				AllowedOverride=-1,CopayAmt=-1,PaidOtherIns=-1,BaseEst=procedure.ProcFee*0.8,ProcDate=procedure.ProcDate,DateCP=procedure.ProcDate,
				CodeSent=ProcedureCodes.GetStringProcCode(procedure.CodeNum),LineNumber=1,
			});
			return claim.ClaimNum;
		}
	}
}
