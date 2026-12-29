// The names in the lists that are not reports (DbHelper.NameLF; the reports: ReportNamesDbTests), in Database Maintenance and in letters: old rows can have NULL where a part of a name was never filled in,
// and CONCAT gives nothing at all then, so the patient's name was blank. Each list is asked directly, on this run's scratch database, for four patients with the same made-up rows: two with every part of
// the name, one without a first name and one without a middle initial and a preferred name.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Crud;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ListNamesDbTests {
		private static readonly List<long> NONE=new List<long>();
		private string _lName="";
		private long _provNum;
		private long _payPlansVersionWas;
		///<summary>In the reverse order of the names: the order of a list is its own.</summary>
		private readonly List<Patient> _listPatients=new List<Patient>();
		private Patient _patientNoFirst=null!;

		private static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		///<summary>"LName, FName" of all four, in order.</summary>
		private string[] Names => new[] { _lName+"A, Fay",_lName+"B, ",_lName+"C, Cy",_lName+"D, Dee" };

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_payPlansVersionWas=PrefC.GetLong(PrefName.PayPlansVersion);
			_lName=Unique("Name");
			_provNum=ProviderT.CreateProvider(Unique("p"),fName:"Fay",lName:"Sample");
			Providers.RefreshCache();
			foreach((string letter,string fName) in new[] { ("D","Dee"),("C","Cy"),("B",""),("A","Fay") }) {
				Patient patient=PatientT.CreatePatient(lName:_lName+letter,fName:fName,middleI:"M",preferredName:"P"+letter,priProvNum:_provNum,address:"1 Example St",city:"Sampleton",state:"OR",zip:"00000");
				if(letter=="B") {
					DataCore.NonQ("UPDATE patient SET FName=NULL,State=NULL WHERE PatNum="+POut.Long(patient.PatNum));
					_patientNoFirst=patient;
				}
				if(letter=="C") {
					DataCore.NonQ("UPDATE patient SET MiddleI=NULL,Preferred=NULL WHERE PatNum="+POut.Long(patient.PatNum));
				}
				_listPatients.Add(patient);
			}
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ProcDb.SkipReason==null) {
				Prefs.UpdateLong(PrefName.PayPlansVersion,_payPlansVersionWas);
			}
		}

		private static void AssertTexts(IEnumerable<string> texts,IEnumerable<string> textsFound) {
			CollectionAssert.AreEqual(texts.ToList(),textsFound.ToList(),string.Join(" | ",textsFound));
		}

		private void AssertInOrder(string log,Func<string,string> funcLine) {
			List<int> listPlaces=Names.Select(x => log.IndexOf(funcLine(x),StringComparison.Ordinal)).ToList();
			Assert.IsTrue(listPlaces.All(x => x>=0),log);
			AssertTexts(listPlaces.OrderBy(x => x).Select(x => x.ToString()),listPlaces.Select(x => x.ToString()));
		}

		private Procedure MakeProcedure(Patient patient,ProcStat procStat,long aptNum=0) {
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",procStat,"",100,DateTime.Today,provNum:_provNum);
			DataCore.NonQ("UPDATE procedurelog SET AptNum="+POut.Long(aptNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			return procedure;
		}

		[TestMethod]
		public void Allergy_AndMedication_WhoHasIt() {
			long allergyDefNum=AllergyDefT.CreateAllergyDef(Unique("Allergy ")).AllergyDefNum;
			long medicationNum=MedicationT.CreateMedication(Unique("Medication ")).MedicationNum;
			foreach(Patient patient in _listPatients) {
				AllergyT.CreateAllergy(patient.PatNum,allergyDefNum);
				MedicationPatT.CreateMedicationPat(patient.PatNum,medicationNum);
			}
			string[] arrayNames=new[] { _lName+"A, Fay PA",_lName+"B,  PB",_lName+"C, Cy ",_lName+"D, Dee PD" };
			AssertTexts(arrayNames,Allergies.GetPatNamesForAllergy(allergyDefNum));
			AssertTexts(arrayNames,Medications.GetPatNamesForMed(medicationNum));
		}

		[TestMethod]
		public void Employer_WhoIsInItsWay() {
			Employer employer=EmployerT.CreateEmployer(Unique("Employer "));
			Carrier carrier=CarrierT.CreateCarrier(Unique("Example Mutual "));
			foreach(Patient patient in _listPatients) {
				DataCore.NonQ("UPDATE patient SET EmployerNum="+POut.Long(employer.EmployerNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
				long planNum=InsPlanT.CreateInsPlan(carrier.CarrierNum).PlanNum;
				DataCore.NonQ("UPDATE insplan SET EmployerNum="+POut.Long(employer.EmployerNum)+" WHERE PlanNum="+POut.Long(planNum));
				InsSubT.CreateInsSub(patient.PatNum,planNum);
			}
			AssertTexts(Names,Employers.DependentPatients(employer).Split("\r\n").OrderBy(x => x,StringComparer.Ordinal));
			List<string> listLines=Employers.DependentInsPlans(employer).Split("\r\n").OrderBy(x => x,StringComparer.Ordinal).ToList();
			Assert.AreEqual(4,listLines.Count);
			for(int i=0;i<4;i++) {
				StringAssert.Contains(listLines[i],Names[i]);
			}
		}

		[TestMethod]
		public void Referral_WhoWasSent() {
			long referralNum=ReferralT.CreateReferralWithoutRefAttach(0,lName:Unique("Specialist"),fName:"Sam").ReferralNum;
			foreach(Patient patient in _listPatients) {
				RefAttaches.Insert(new RefAttach { PatNum=patient.PatNum,ReferralNum=referralNum,RefType=ReferralType.RefTo,RefDate=DateTime.Today,Note="" });
			}
			AssertTexts(Names,RefAttaches.GetPats(referralNum,ReferralType.RefTo).OrderBy(x => x,StringComparer.Ordinal));
		}

		[TestMethod]
		public void SendClaims_History() {
			DateTime dateTime=new DateTime(2031,5,6,9,0,0);
			void Insert(long patNum,string nameRaw) {
				EtransCrud.Insert(new Etrans { PatNum=patNum,PatientNameRaw=nameRaw,DateTimeTrans=dateTime,Etype=EtransType.ClaimSent,ClaimNum=1,Note="",AckCode="",CarrierNameRaw="",TranSetId835="" });
				DataCore.NonQ("UPDATE etrans SET DateTimeTrans="+POut.DateT(dateTime)+" WHERE PatNum="+POut.Long(patNum));
			}
			_listPatients.ForEach(x => Insert(x.PatNum,""));
			Insert(0,_lName+"E as it came");
			Insert(987654321,"nobody");//the patient isn't there: blank, as before
			DataTable table=Etranss.RefreshHistory(dateTime.Date,dateTime.Date,new List<EtransType> { EtransType.ClaimSent });
			AssertTexts(new[] { "" }.Concat(Names).Append(_lName+"E as it came"),table.Select().Select(x => x["patName"].ToString()!).OrderBy(x => x,StringComparer.Ordinal));
		}

		[TestMethod]
		public void CardTransactions() {
			DateTime dateTime=new DateTime(2031,6,7,9,0,0);
			foreach(Patient patient in _listPatients) {
				long num=XWebResponseCrud.Insert(new XWebResponse { PatNum=patient.PatNum,TransactionStatus=XWebTransactionStatus.HpfCompletePaymentApproved,ResponseCode=(int)XWebResponseCodes.Approval,Amount=10 });
				DataCore.NonQ("UPDATE xwebresponse SET DateTUpdate="+POut.DateT(dateTime)+" WHERE XWebResponseNum="+POut.Long(num));
				PayConnectResponseWebCrud.Insert(new PayConnectResponseWeb { PatNum=patient.PatNum,ProcessingStatus=PayConnectWebStatus.Completed,TransType=OpenPmsDentalBusiness.PayConnectService.transType.SALE,Amount=11,
					DateTimeCompleted=dateTime.AddHours(1) });
			}
			DataTable table=XWebResponses.GetApprovedTransactions(NONE,dateTime.Date,dateTime.Date);
			AssertTexts(Names.Concat(Names),table.Select().Select(x => x["Patient"].ToString()!));//one time each, then by name
		}

		[TestMethod]
		public void RecurringCharges_OfABalance_AndOfAPaymentPlan() {
			foreach(Patient patient in _listPatients) {
				CreditCardT.CreateCard(patient.PatNum,10,DateTime.Today,0,canChargeWhenZeroBal:true);
				PayPlan payPlan=PayPlanT.CreatePayPlan(patient.PatNum,100,50,DateTime.Today,_provNum);
				CreditCardT.CreateCard(patient.PatNum,10,DateTime.Today,payPlan.PayPlanNum,canChargeWhenZeroBal:true);
			}
			AssertTexts(Names.SelectMany(x => new[] { x,x }),
				CreditCards.GetRecurringChargeList(NONE,DateTime.Today).Where(x => _listPatients.Exists(y => y.PatNum==x.RecurringCharge.PatNum)).Select(x => x.PatName));
		}

		[TestMethod]
		public void RecentRecalls() {
			DateTime dateTime=new DateTime(2031,7,8,9,0,0);
			long commType=Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL);
			_listPatients.ForEach(x => CommlogT.CreateCommlog(x.PatNum,commDateTime:dateTime,itemMode:CommItemMode.Mail,commType:commType));
			AssertTexts(Names,Recalls.GetRecentRecalls(dateTime.Date,dateTime.Date,NONE).Select(x => x.PatientName));
		}

		[TestMethod]
		public void InvoiceOfASuperFamily_WhatCanBeChosen() {
			Prefs.UpdateLong(PrefName.PayPlansVersion,(long)PayPlanVersions.AgeCreditsAndDebits);
			long superFamily=_listPatients[0].PatNum;
			foreach(Patient patient in _listPatients) {
				DataCore.NonQ("UPDATE patient SET SuperFamily="+POut.Long(superFamily)+",HasSuperBilling=1 WHERE PatNum="+POut.Long(patient.PatNum));
				MakeProcedure(patient,ProcStat.C);
				AdjustmentT.MakeAdjustment(patient.PatNum,-5,DateTime.Today,DateTime.Today,provNum:_provNum);
				PayPlanChargeT.CreateOne(987654321,patient.PatNum,patient.PatNum,DateTime.Today,50);
			}
			AssertTexts(Names.SelectMany(x => new[] { x,x,x }),Patients.GetSuperFamProcAdjustsPPCharges(superFamily).Select().Select(x => x["PatName"].ToString()!).OrderBy(x => x,StringComparer.Ordinal));
		}

		[TestMethod]
		public void DatabaseMaintenance_WhoseAppointmentsAndClaims() {
			Carrier carrier=CarrierT.CreateCarrier(Unique("Example Mutual "));
			foreach(Patient patient in _listPatients) {
				MakeProcedure(patient,ProcStat.TP,AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddHours(9),0,_provNum,aptStatus:ApptStatus.Complete).AptNum);
				Procedure procedure=MakeProcedure(patient,ProcStat.C,AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddHours(10),0,_provNum).AptNum);
				long planNum=InsPlanT.CreateInsPlan(carrier.CarrierNum).PlanNum;
				long insSubNum=InsSubT.CreateInsSub(patient.PatNum,planNum).InsSubNum;
				long claimNum=Claims.Insert(new Claim { PatNum=patient.PatNum,PlanNum=planNum,InsSubNum=insSubNum,DateService=DateTime.Today,DateSent=DateTime.Today,ClaimType="P",ClaimStatus="S" });
				for(int i=0;i<2;i++) {
					ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,planNum,insSubNum,DateTime.Today,claimNum:claimNum);
				}
			}
			AssertInOrder(DatabaseMaintenances.AppointmentCompleteWithTpAttached(false,DbmMode.Breakdown),x => "-"+x+"  Appt Date:");
			AssertInOrder(DatabaseMaintenances.AppointmentScheduledWithCompletedProcs(false,DbmMode.Breakdown),x => "-"+x+"  Appt Date:");
			CultureInfo cultureInfoWas=Thread.CurrentThread.CurrentCulture;
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");//a tool for Canada
				string log=DatabaseMaintenances.ClaimProcsWithPartialDuplicates(false,DbmMode.Breakdown);
				foreach(string name in Names) {
					StringAssert.Contains(log,"Patient: "+name+"  Code Sent:");
				}
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfoWas;
			}
		}

		///<summary>What goes into the letter: names, and the line with the city, of others than the patient.</summary>
		[TestMethod]
		public void Letter_NamesAndCityLinesOfOthers() {
			string[] arrayFields=new[] { "Guarantor","SubscriberNameFL","TPResponsPartyNameFL","TPResponsPartyCityStZip","CarrierCityStZip" };
			LetterMerge letterMerge=new LetterMerge { Description=Unique("Letter "),TemplateName="x.docx",DataFileName="x.txt",Category=0 };
			LetterMerges.Insert(letterMerge);
			foreach(string field in arrayFields) {
				LetterMergeFields.Insert(new LetterMergeField { LetterMergeNum=letterMerge.LetterMergeNum,FieldName=field });
			}
			LetterMergeFields.RefreshCache();
			string GetLetter(Patient patient) {
				DataTable table=LetterMergesQueries.GetLetterMergeInfo(patient,letterMerge);
				return string.Join("|",arrayFields.Select(x => table.Rows[0][x].ToString()));
			}
			void MakePatientOf(Patient patient,Patient patientOther,string state) {
				Carrier carrier=CarrierT.CreateCarrier(Unique("Example Mutual "));
				DataCore.NonQ("UPDATE carrier SET City='Exampleville',State="+state+",Zip='00001' WHERE CarrierNum="+POut.Long(carrier.CarrierNum));
				long insSubNum=InsSubT.CreateInsSub(patientOther.PatNum,InsPlanT.CreateInsPlan(carrier.CarrierNum).PlanNum).InsSubNum;
				PatPlanT.CreatePatPlan(1,patient.PatNum,insSubNum);
				DataCore.NonQ("UPDATE patient SET Guarantor="+POut.Long(patientOther.PatNum)+" WHERE PatNum="+POut.Long(patient.PatNum));
				TreatPlanCrud.Insert(new TreatPlan { PatNum=patient.PatNum,DateTP=DateTime.Today,ResponsParty=patientOther.PatNum,Heading="",Note="",Signature="",SignaturePractice="",SignatureText="",
					SignaturePracticeText="" });
			}
			Patient patientA=_listPatients.Last();
			Patient patientD=_listPatients.First();
			MakePatientOf(patientA,_patientNoFirst,"NULL");
			Assert.AreEqual(" "+_lName+"B| "+_lName+"B| "+_lName+"B|Sampleton,  00000|Exampleville,  00001",GetLetter(patientA));
			MakePatientOf(patientD,patientA,"'OR'");
			Assert.AreEqual("Fay "+_lName+"A|Fay "+_lName+"A|Fay "+_lName+"A|Sampleton, OR 00000|Exampleville, OR 00001",GetLetter(patientD));
			//Without insurance and without a treatment plan
			Assert.AreEqual("Cy "+_lName+"C||||",GetLetter(_listPatients[1]));
		}
	}
}
