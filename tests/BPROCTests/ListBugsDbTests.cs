// Bugs of the lists (docs/port-notes/READS-RECALLS.md, part 7): the Reactivation list selects the rows staff chose and lists everybody without a limit;
// the Recall list and its letters count reminders alike; the ASAP list shows the carrier;
// the e-mail inbox takes an empty date box as no limit, reads again what was deleted, and writes numbers into the Audit Trail; a program alert is marked
// as read once. The windows are built in memory. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Recall=OpenPmsDentalBusiness.Recall;

namespace BPROCTests {
	[TestClass]
	public class ListBugsDbTests {
		private const string MAILBOX="frontdesk@example.com";

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//what the test saves goes to this database, as the API would save it
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
		}

		#region Helpers
		private static void WithPrefs(Action action,params (PrefName PrefName,string Value)[] arrayPrefs) {
			List<(PrefName PrefName,string Value)> listWas=arrayPrefs.Select(x => (x.PrefName,PrefC.GetString(x.PrefName))).ToList();
			try {
				foreach((PrefName prefName,string value) in arrayPrefs) {
					Prefs.UpdateString(prefName,value);
				}
				action();
			}
			finally {
				foreach((PrefName prefName,string value) in listWas) {
					Prefs.UpdateString(prefName,value);
				}
			}
		}

		///<summary>Does what the test says in the window, and gives the texts of the message boxes. A question is answered with OK, any other window is closed.</summary>
		private static List<string> InWindow<T>(Func<T> funcMake,string methodLoad,Action<T> action) where T : Form {
			return WindowRig.Run(() => {
				using T form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,methodLoad);
				action(form);
			},form => {
				System.Windows.Forms.Button? button=form.Controls.Find("butOK",true).OfType<System.Windows.Forms.Button>().FirstOrDefault();
				if(button==null) {
					return false;
				}
				form.BeginInvoke(new Action(() => button.PerformClick()));
				return true;
			});
		}
		#endregion Helpers

		#region Reactivation list
		///<summary>A patient last seen some years ago, who belongs on the list.</summary>
		private static Patient NewPatientToReactivate() {
			Patient patient=PatientT.CreatePatient(suffix:"React",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,DateTime.Today.AddYears(-3),provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			return patient;
		}

		///<summary>The commlog type Reactivation, which the list needs.</summary>
		private static long GetReactivationCommType() {
			string value=CommItemTypeAuto.REACT.GetDescription(true);
			if(!Defs.GetDefsForCategory(DefCat.CommLogTypes,true).Any(x => x.ItemValue==value)) {
				DefT.CreateDefinition(DefCat.CommLogTypes,"Reactivation",value);
				Cache.Refresh(InvalidType.Defs);
			}
			return Commlogs.GetTypeAuto(CommItemTypeAuto.REACT);
		}

		///<summary>An empty box in Reactivation Setup is kept as -1 and means no limit. The list asked for fewer than -1 contacts, and so left out everybody ever contacted.</summary>
		[TestMethod]
		public void ReactivationList_WithoutALimit_ListsThoseContactedBefore() {
			long commType=GetReactivationCommType();
			Patient patientNever=NewPatientToReactivate();
			Patient patientTwice=NewPatientToReactivate();
			for(int i=1;i<=2;i++) {
				OpenPmsDentalBusiness.Crud.CommlogCrud.Insert(new Commlog { PatNum=patientTwice.PatNum,CommDateTime=DateTime.Today.AddDays(-30*i),CommType=commType,Note="Called" });
			}
			string Listed(int countContactMax) {
				List<long> listPatNums=new List<long>();
				WithPrefs(() => {
					DataTable table=Reactivations.GetReactivationList(DateTime.MaxValue,DateTime.MinValue,false,false,false,0,-1,0,0,ReactivationListSort.LastSeen,RecallListShowNumberReminders.All);
					listPatNums=table.Rows.Cast<DataRow>().Select(x => PIn.Long(x["PatNum"].ToString())).ToList();
				},(PrefName.ReactivationContactInterval,"-1"),(PrefName.ReactivationCountContactMax,countContactMax.ToString()));
				return (listPatNums.Contains(patientNever.PatNum) ? "never " : "")+(listPatNums.Contains(patientTwice.PatNum) ? "twice" : "");
			}
			Assert.AreEqual("never twice",Listed(-1));
			Assert.AreEqual("never twice",Listed(3));
			Assert.AreEqual("never ",Listed(2));
			Assert.AreEqual("never ",Listed(0));
		}
		#endregion Reactivation list

		#region Recall and ASAP lists
		private static Recall NewRecall(Patient patient,DateTime datePrevious=new DateTime(),RecallPriority recallPriority=RecallPriority.Normal) {
			return RecallT.CreateRecall(patient.PatNum,RecallTypes.GetDeepCopy().First().RecallTypeNum,DateTime.Today,new Interval(0,0,6,0),datePrevious:datePrevious,priority:recallPriority);
		}

		///<summary>Reminders by two ways on one day are two. The list counted every entry, the letters the days and the ways, both also an entry of the day of the previous recall as
		///well: which letter went out was not the one that the list's number promised.</summary>
		[TestMethod]
		public void RecallReminders_CountOnceForEachDayAndSource_InTheListAndForTheLetters() {
			Patient patient=PatientT.CreatePatient(suffix:"Recall",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			DateTime datePrevious=DateTime.Today.AddDays(-200);
			Recall recall=NewRecall(patient,datePrevious);
			void AddReminder(DateTime dateTime,CommItemSource commItemSource) {
				OpenPmsDentalBusiness.Crud.CommlogCrud.Insert(new Commlog { PatNum=patient.PatNum,CommDateTime=dateTime,CommSource=commItemSource,Note="Reminder",
					CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL) });
			}
			AddReminder(datePrevious.AddHours(10),CommItemSource.User);//with the visit itself: before this recall
			AddReminder(DateTime.Today.AddDays(-100).AddHours(9),CommItemSource.ProgramLink);
			AddReminder(DateTime.Today.AddDays(-100).AddHours(10),CommItemSource.ProgramLink);//the same way on the same day
			AddReminder(DateTime.Today.AddDays(-100).AddHours(11),CommItemSource.User);
			string CountInList(RecallListShowNumberReminders showNumberReminders) {
				DataTable table=Recalls.GetRecallList(DateTime.Today.AddDays(-1),DateTime.Today.AddDays(1),false,0,-1,0,RecallListSort.DueDate,showNumberReminders,-1,doShowReminded:true);
				return string.Join(",",table.Rows.OfType<DataRow>().Where(x => x["RecallNum"].ToString()==recall.RecallNum.ToString()).Select(x => x["numberOfReminders"].ToString()));
			}
			string listAll="",listOne="",listTwo="";
			WithPrefs(() => {
				listAll=CountInList(RecallListShowNumberReminders.All);
				listOne=CountInList(RecallListShowNumberReminders.One);
				listTwo=CountInList(RecallListShowNumberReminders.Two);
			},(PrefName.RecallTypesShowingInList,""));
			string countInLetters=Recalls.GetAddrTable(new List<long> { recall.RecallNum },false).Rows[0]["numberOfReminders"].ToString()!;
			Assert.AreEqual("list 2, letters 2","list "+listAll+", letters "+countInLetters);
			Assert.AreEqual("",listOne);
			Assert.AreEqual("2",listTwo);
		}

		///<summary>The recalls of the ASAP list had no cell for the column Carrier Name: it stayed empty, and the columns after it moved one to the left.</summary>
		[TestMethod]
		public void AsapList_ShowsTheCarrier_AndNoColumnMoves() {
			Patient patient=PatientT.CreatePatient(suffix:"Asap",lName:"Sample",fName:"Jane",priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Sample Dental").CarrierNum);
			PatPlanT.CreatePatPlan(1,patient.PatNum,InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum).InsSubNum);
			Recall recall=NewRecall(patient,recallPriority:RecallPriority.ASAP);
			recall.Note="Mornings only";
			OpenPmsDentalBusiness.Crud.RecallCrud.Update(recall);
			List<DisplayField> listDisplayFieldsWas=DisplayFields.GetForCategory(DisplayFieldCategory.RecallList);
			void SaveColumns(List<DisplayField> listDisplayFields) {
				DisplayFields.SaveListForCategory(listDisplayFields,DisplayFieldCategory.RecallList,DisplayFields.GetForCategory(DisplayFieldCategory.RecallList));
				Cache.Refresh(InvalidType.DisplayFields);
			}
			SaveColumns(new List<DisplayField> { new DisplayField("Patient",120,DisplayFieldCategory.RecallList),
				new DisplayField("Carrier Name",100,DisplayFieldCategory.RecallList),new DisplayField("Note",214,DisplayFieldCategory.RecallList) });
			try {
				InWindow(() => new FormASAP(),"FormASAP_Load",formASAP => {
					WindowRig.Call(formASAP,"FillGridRecalls");
					GridOD gridRecalls=WindowRig.Get<GridOD>(formASAP,"gridRecalls");
					GridRow gridRow=gridRecalls.ListGridRows.Single(x => ((Recall)x.Tag).RecallNum==recall.RecallNum);
					Assert.AreEqual(patient.LName+", "+patient.FName+"|Sample Dental|Mornings only",string.Join("|",gridRow.Cells.Select(x => x.Text)));
				});
			}
			finally {
				SaveColumns(listDisplayFieldsWas);
			}
		}
		#endregion Recall and ASAP lists

	}
}
