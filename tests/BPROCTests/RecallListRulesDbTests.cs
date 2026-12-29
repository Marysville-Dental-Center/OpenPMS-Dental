// Bugs of the Recall List and the Reactivation list (docs/port-notes/READS-RECALLS.md, part 5: LB4 to LB7 and LB9), on the database: rows alike in what is sorted by keep one order, the primary insurance is
// named first, the last contact is written as the computer writes dates, a recall type without procedures conflicts with nothing, and the days between two contacts are whole days. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class RecallListRulesDbTests {
		private static readonly DateTime _dateDue=new DateTime(2031,5,6);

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

		private static Patient NewPatient(string lName,string fName,long guarantor=0) {
			return PatientT.CreatePatient(lName:lName,fName:fName,priProvNum:PrefC.GetLong(PrefName.PracticeDefaultProv),guarantor:guarantor);
		}

		private static Recall NewRecall(Patient patient,DateTime dateDue) {
			return RecallT.CreateRecall(patient.PatNum,RecallTypes.GetDeepCopy().First().RecallTypeNum,dateDue,new Interval(0,0,6,0));
		}

		///<summary>The first names in the list's order, of the patients given.</summary>
		private static string ListRecalls(bool doGroupFamilies,RecallListSort recallListSort,params Patient[] arrayPatients) {
			DataTable table=new DataTable();
			WithPrefs(() => {
				table=Recalls.GetRecallList(_dateDue.AddDays(-9),_dateDue.AddDays(9),doGroupFamilies,0,new List<long>(),0,recallListSort,RecallListShowNumberReminders.All,-1,doShowReminded:true);
			},(PrefName.RecallTypesShowingInList,""));
			return NameThem(table,arrayPatients);
		}

		private static DataTable GetReactivations(bool doGroupFamilies,ReactivationListSort reactivationListSort,int contactInterval=-1) {
			DataTable table=new DataTable();
			WithPrefs(() => {
				table=Reactivations.GetReactivationList(DateTime.MaxValue,DateTime.MinValue,doGroupFamilies,false,false,0,new List<long>(),0,0,reactivationListSort,RecallListShowNumberReminders.All);
			},(PrefName.ReactivationContactInterval,contactInterval.ToString()),(PrefName.ReactivationCountContactMax,"-1"));
			return table;
		}

		private static string NameThem(DataTable table,params Patient[] arrayPatients) {
			return string.Join(",",table.Rows.Cast<DataRow>().Select(x => arrayPatients.FirstOrDefault(y => y.PatNum==PIn.Long(x["PatNum"].ToString()))).Where(x => x!=null).Select(x => x!.FName));
		}

		private static long GetReactivationCommType() {
			string value=CommItemTypeAuto.REACT.GetDescription(true);
			if(!Defs.GetDefsForCategory(DefCat.CommLogTypes,true).Any(x => x.ItemValue==value)) {
				DefT.CreateDefinition(DefCat.CommLogTypes,"Reactivation",value);
				Cache.Refresh(InvalidType.Defs);
			}
			return Commlogs.GetTypeAuto(CommItemTypeAuto.REACT);
		}

		private static void SetSeen(Patient patient) {
			ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,DateTime.Today.AddYears(-3),provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
		}

		private static void AddContact(Patient patient,DateTime dateTime) {
			OpenPmsDentalBusiness.Crud.CommlogCrud.Insert(new Commlog { PatNum=patient.PatNum,CommDateTime=dateTime,CommType=GetReactivationCommType(),Note="Called" });
		}
		#endregion Helpers

		#region LB4: one order
		///<summary>Alike in due date and name: by the guarantor's number, whatever the order in which the recalls were made.</summary>
		[TestMethod]
		public void RecallList_RowsThatAreAlike_KeepOneOrder() {
			Patient patientFirst=NewPatient("Sample","One");
			Patient patientSecond=NewPatient("Sample","Two");
			NewRecall(patientSecond,_dateDue);
			NewRecall(patientFirst,_dateDue);
			Assert.AreEqual("One,Two",ListRecalls(false,RecallListSort.DueDate,patientFirst,patientSecond));
			Assert.AreEqual("One,Two",ListRecalls(false,RecallListSort.BillingType,patientFirst,patientSecond));
		}

		///<summary>Two families whose guarantors have the same name were mixed when grouped and sorted by name.</summary>
		[TestMethod]
		public void RecallList_TwoFamiliesOfOneName_StandApart() {
			(Patient[] arrayPatients,Action<Action<Patient,int>> forEach)=NewFamiliesOfOneName();
			forEach((patient,i) => NewRecall(patient,_dateDue.AddDays(i)));
			Assert.AreEqual("Ann,Cal,Ben",ListRecalls(true,RecallListSort.Alphabetical,arrayPatients));
		}

		[TestMethod]
		public void ReactivationList_TwoFamiliesOfOneName_StandApart() {
			GetReactivationCommType();
			(Patient[] arrayPatients,Action<Action<Patient,int>> forEach)=NewFamiliesOfOneName();
			forEach((patient,i) => SetSeen(patient));
			Assert.AreEqual("Ann,Cal,Ben",NameThem(GetReactivations(true,ReactivationListSort.Alphabetical),arrayPatients));
		}

		///<summary>Ann and Cal of the first family, Ben of the second.</summary>
		private static (Patient[] arrayPatients,Action<Action<Patient,int>> forEach) NewFamiliesOfOneName() {
			Patient guarantorFirst=NewPatient("Alike","Pat");
			Patient guarantorSecond=NewPatient("Alike","Pat");
			Patient[] arrayPatients=new[] { NewPatient("Alike","Ann",guarantorFirst.PatNum),NewPatient("Alike","Ben",guarantorSecond.PatNum),NewPatient("Alike","Cal",guarantorFirst.PatNum) };
			return (arrayPatients,action => {
				for(int i=0;i<arrayPatients.Length;i++) {
					action(arrayPatients[i],i);
				}
			});
		}

		///<summary>Last seen on the same day: by name.</summary>
		[TestMethod]
		public void ReactivationList_SeenOnTheSameDay_IsByName() {
			GetReactivationCommType();
			Patient patientZ=NewPatient("Zeta","Zoe");
			Patient patientA=NewPatient("Alpha","Abe");
			SetSeen(patientZ);
			SetSeen(patientA);
			Assert.AreEqual("Abe,Zoe",NameThem(GetReactivations(false,ReactivationListSort.LastSeen),patientZ,patientA));
		}
		#endregion LB4: one order

		#region LB5: the primary insurance first
		[TestMethod]
		public void RecallList_NamesThePrimaryInsuranceFirst() {
			Patient patient=NewPatient("Sample","Insured");
			void AddPlan(byte ordinal,string carrierName) {
				InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(carrierName).CarrierNum);
				PatPlanT.CreatePatPlan(ordinal,patient.PatNum,InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum).InsSubNum);
			}
			AddPlan(2,"Second Sample Dental");//entered first
			AddPlan(1,"First Sample Dental");
			Recall recall=NewRecall(patient,_dateDue);
			DataTable table=new DataTable();
			WithPrefs(() => {
				table=Recalls.GetRecallList(_dateDue,_dateDue,false,0,new List<long>(),0,RecallListSort.DueDate,RecallListShowNumberReminders.All,-1,doShowReminded:true);
			},(PrefName.RecallTypesShowingInList,""));
			Assert.AreEqual("First Sample Dental,\r\nSecond Sample Dental",table.Rows.Cast<DataRow>().Single(x => x["RecallNum"].ToString()==recall.RecallNum.ToString())["carrierName"].ToString());
		}
		#endregion LB5: the primary insurance first

		#region LB6 and LB9: the last contact
		[TestMethod]
		public void ReactivationList_WritesTheLastContactAsTheComputerDoes() {
			Patient patient=NewPatient("Sample","Contacted");
			SetSeen(patient);
			DateTime dateTimeContact=DateTime.Today.AddDays(-40).AddHours(14).AddMinutes(5);
			AddContact(patient,dateTimeContact);
			DataRow row=GetReactivations(false,ReactivationListSort.LastSeen).Rows.Cast<DataRow>().Single(x => x["PatNum"].ToString()==patient.PatNum.ToString());
			Assert.AreEqual(dateTimeContact.ToString(),row["DateLastContacted"].ToString());
		}

		///<summary>The hour of the contact decided: one at 10:00 counted a day longer than one at midnight.</summary>
		[TestMethod]
		public void ReactivationList_TheDaysBetweenContacts_AreWholeDays() {
			const int INTERVAL=30;
			Patient patientMidnight=NewPatient("Sample","Midnight");
			Patient patientMorning=NewPatient("Sample","Morning");
			Patient patientLater=NewPatient("Sample","Later");
			Patient[] arrayPatients=new[] { patientMidnight,patientMorning,patientLater };
			foreach(Patient patient in arrayPatients) {
				SetSeen(patient);
			}
			AddContact(patientMidnight,DateTime.Today.AddDays(-INTERVAL));
			AddContact(patientMorning,DateTime.Today.AddDays(-INTERVAL).AddHours(10));
			AddContact(patientLater,DateTime.Today.AddDays(-INTERVAL+1).AddHours(23).AddMinutes(59));
			Assert.AreEqual("Midnight,Morning",NameThem(GetReactivations(false,ReactivationListSort.LastSeen,contactInterval:INTERVAL),arrayPatients));
			Assert.AreEqual("Later,Midnight,Morning",NameThem(GetReactivations(false,ReactivationListSort.LastSeen,contactInterval:-1),arrayPatients));
		}
		#endregion LB6 and LB9: the last contact

		#region LB7: conflicting types
		///<summary>A prophy patient with a prophy visit ahead was named as conflicting while no procedures were set up for the perio type.</summary>
		[TestMethod]
		public void ConflictingTypes_ATypeWithoutProcedures_ConflictsWithNothing() {
			RecallType recallTypeProphy=RecallTypeT.CreateRecallType("Prophy sample","Z1110");
			RecallType recallTypePerio=RecallTypeT.CreateRecallType("Perio sample","Z4910");
			RecallTriggers.RefreshCache();//a type without triggers is not in use
			Patient patient=NewPatient("Sample","Cleaning");
			long provNum=PrefC.GetLong(PrefName.PracticeDefaultProv);
			RecallT.CreateRecall(patient.PatNum,recallTypeProphy.RecallTypeNum,_dateDue,new Interval(0,0,6,0));
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddDays(20).AddHours(9),0,provNum);
			ProcedureT.CreateProcedure(patient,"Z1110",ProcStat.TP,"",100,DateTime.Today.AddDays(20),provNum:provNum,aptNum:appointment.AptNum);
			bool IsConflicting() {
				bool isConflicting=false;
				WithPrefs(() => isConflicting=Recalls.GetConflictingPatNums(new List<long> { patient.PatNum }).Contains(patient.PatNum),
					(PrefName.RecallTypeSpecialProphy,recallTypeProphy.RecallTypeNum.ToString()),(PrefName.RecallTypeSpecialPerio,recallTypePerio.RecallTypeNum.ToString()));
				return isConflicting;
			}
			Assert.IsFalse(IsConflicting(),"scheduled for its own type");
			DataCore.NonQ("UPDATE recalltype SET Procedures='' WHERE RecallTypeNum="+POut.Long(recallTypePerio.RecallTypeNum));
			RecallTypes.RefreshCache();
			Assert.IsFalse(IsConflicting(),"the other type has no procedures");
			ProcedureT.CreateProcedure(patient,"Z4910",ProcStat.TP,"",100,DateTime.Today.AddDays(20),provNum:provNum,aptNum:appointment.AptNum);
			DataCore.NonQ("UPDATE recalltype SET Procedures='Z4910' WHERE RecallTypeNum="+POut.Long(recallTypePerio.RecallTypeNum));
			RecallTypes.RefreshCache();
			Assert.IsTrue(IsConflicting(),"scheduled for the other type");
		}
		#endregion LB7: conflicting types
	}
}
