// "All" in a clinic box (docs/decisions/owner-questions.md, 2026-12-27): for a user who is limited to clinics it is their clinics, and rows without a clinic are shown to
// everybody. Rows of the user's clinic, of another clinic and of none, in each list and report that took every clinic; for everybody else nothing changes. On this run's scratch
// database (ScratchDb) with made-up rows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using Crud=OpenPmsDentalBusiness.Crud;

namespace ODOPTSTests {
	[TestClass]
	public class ClinicsOfAllTests {
		///<summary>The number that a clinic box gives for "All".</summary>
		private const long CLINIC_NUM_ALL=-2;
		private string? _prefClinicsOld;
		private long _clinicNumWas;
		private Userod _userodWas=null!;
		private Clinic _clinicOwn=null!;
		private Clinic _clinicHidden=null!;
		private Clinic _clinicOther=null!;
		private Userod _userodLimited=null!;
		private long _provNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_prefClinicsOld=ScratchDb.GetPrefRaw("EasyNoClinics");
			_clinicNumWas=Clinics.ClinicNum;
			_userodWas=Security.CurUser;
			ScratchDb.SetPrefRaw("EasyNoClinics","0");
			_provNum=PrefC.GetLong(PrefName.PracticeDefaultProv);
			_clinicOwn=ClinicT.CreateClinic(SetupBugKit.NewName("Own "));
			_clinicHidden=ClinicT.CreateClinic(SetupBugKit.NewName("Hidden "));
			_clinicOther=ClinicT.CreateClinic(SetupBugKit.NewName("Other "));
			DataCore.NonQ("UPDATE clinic SET IsHidden=1 WHERE ClinicNum="+POut.Long(_clinicHidden.ClinicNum));
			Clinics.RefreshCache();
			_userodLimited=NewLimitedUser(_clinicOwn,_clinicHidden);
		}

		private static Userod NewLimitedUser(params Clinic[] arrayClinics) {
			Userod userod=UserodT.CreateUser(userGroupNumbers:new List<long> { UserGroupT.CreateUserGroup(SetupBugKit.NewName("Group ")) },clinicNum:arrayClinics[0].ClinicNum,
				isClinicIsRestricted:true);
			foreach(Clinic clinic in arrayClinics) {
				UserClinics.Insert(new UserClinic(clinic.ClinicNum,userod.UserNum));
			}
			UserClinics.RefreshCache();
			return userod;
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_userodLimited==null) {
				return;//no database
			}
			Security.CurUser=_userodWas;
			Clinics.SetClinicNum(_clinicNumWas);
			DataCore.NonQ("DELETE FROM userclinic WHERE UserNum="+POut.Long(_userodLimited.UserNum));
			DataCore.NonQ("DELETE FROM clinic WHERE ClinicNum IN("+string.Join(",",new[] { _clinicOwn,_clinicHidden,_clinicOther }.Select(x => POut.Long(x.ClinicNum)))+")");
			ScratchDb.SetPrefRaw("EasyNoClinics",_prefClinicsOld??"1");
			Cache.Refresh(InvalidType.UserClinics);
			Clinics.RefreshCache();
		}

		///<summary>Makes one row for the user's clinic, one for another and one without a clinic; the function returns the row's key. Then reads the list as "All" for the limited user, and
		///as "All" for somebody who is not limited; the function returns the keys shown.</summary>
		private void Check(Func<long,string,long> funcMake,Func<List<long>,IEnumerable<long>> funcRead) {
			Dictionary<string,long> dictKeys=new Dictionary<string,long> { ["own"]=funcMake(_clinicOwn.ClinicNum,"Own"),["other"]=funcMake(_clinicOther.ClinicNum,"Other"),
				["none"]=funcMake(0,"None") };
			string Shown(Userod userod) {
				Security.CurUser=userod;
				try {
					HashSet<long> hashSetShown=funcRead(Clinics.GetClinicNumsLimit(userod,CLINIC_NUM_ALL)).ToHashSet();
					return string.Join(" ",dictKeys.Where(x => hashSetShown.Contains(x.Value)).Select(x => x.Key));
				}
				finally {
					Security.CurUser=_userodWas;
				}
			}
			Assert.AreEqual("limited: own none; not limited: own other none","limited: "+Shown(_userodLimited)+"; not limited: "+Shown(_userodWas));
		}

		private long NewPatNum(long clinicNum,string fName) {
			return PatientT.CreatePatient(clinicNum:clinicNum,lName:"Sample",fName:fName,priProvNum:_provNum).PatNum;
		}

		private static IEnumerable<long> Longs(DataTable table,string column) {
			return table.Rows.Cast<DataRow>().Select(x => PIn.Long(x[column].ToString()));
		}

		#region What All stands for
		[TestMethod]
		public void All_IsTheUsersClinics_HiddenOnesToo_AndNoClinic() {
			CollectionAssert.AreEquivalent(new List<long> { _clinicOwn.ClinicNum,_clinicHidden.ClinicNum,0 },Clinics.GetClinicNumsOfAll(_userodLimited));
			CollectionAssert.AreEqual(new List<long> { 0 },Clinics.GetClinicNumsOfAll(new Userod { UserNum=long.MaxValue,ClinicIsRestricted=true }),"A user limited to clinics who has none.");
			Assert.AreEqual(0,Clinics.GetClinicNumsOfAll(_userodWas).Count,"Not limited.");
			CollectionAssert.AreEqual(new List<long> { _clinicOther.ClinicNum },Clinics.GetClinicNumsLimit(_userodWas,_clinicOther.ClinicNum),"One clinic is that clinic.");
			CollectionAssert.AreEqual(new List<long> { 0 },Clinics.GetClinicNumsLimit(_userodWas,0),"Unassigned.");
			Assert.AreEqual("",Clinics.GetAndInClinics("a.ClinicNum",new List<long>()));
			Assert.AreEqual(" AND a.ClinicNum IN(3,4) ",Clinics.GetAndInClinics("a.ClinicNum",new List<long> { 3,4 }));
			Assert.AreEqual(" AND (a.ClinicNum IN(3,0) OR a.ClinicNum<0) ",Clinics.GetAndInClinics("a.ClinicNum",new List<long> { 3,0 }),"-1 in rows of earlier versions is no clinic.");
			Assert.IsTrue(Clinics.IsInClinics(-1,new List<long> { 3,0 }));
			Assert.IsTrue(Clinics.IsInClinics(3,new List<long> { 3,0 }));
			Assert.IsFalse(Clinics.IsInClinics(-1,new List<long> { 3 }));
			Assert.IsFalse(Clinics.IsInClinics(4,new List<long> { 3,0 }));
			ScratchDb.SetPrefRaw("EasyNoClinics","1");
			Assert.AreEqual(0,Clinics.GetClinicNumsOfAll(_userodLimited).Count,"Clinics off.");
			Assert.AreEqual(0,Clinics.GetClinicNumsLimit(_userodLimited,0).Count,"Clinics off.");
		}

		[TestMethod]
		public void TheClinicBox_GivesTheClinicsToShow() {
			string Read(Userod userod,bool isMultiSelect,Action<ComboBoxClinicPicker> actionSelect,Func<ComboBoxClinicPicker,List<long>> funcRead) {
				string result="";
				Security.CurUser=userod;
				try {
					SetupBugKit.RunSta(() => {
						using ComboBoxClinicPicker comboBoxClinicPicker=new ComboBoxClinicPicker { IsMultiSelect=isMultiSelect,IncludeAll=true };
						actionSelect(comboBoxClinicPicker);
						Dictionary<long,string> dictNames=new Dictionary<long,string> { [_clinicOwn.ClinicNum]="own",[_clinicHidden.ClinicNum]="hidden",[_clinicOther.ClinicNum]="other",[0]="none" };
						result=string.Join(" ",funcRead(comboBoxClinicPicker).Where(x => dictNames.ContainsKey(x)).Select(x => dictNames[x]).OrderBy(x => x,StringComparer.Ordinal));
					});
				}
				finally {
					Security.CurUser=_userodWas;
				}
				return result;
			}
			//One clinic at a time
			Assert.AreEqual("hidden none own",Read(_userodLimited,false,x => x.IsAllSelected=true,x => x.ListClinicNumsLimit));
			Assert.AreEqual("own",Read(_userodLimited,false,x => x.ClinicNumSelected=_clinicOwn.ClinicNum,x => x.ListClinicNumsLimit));
			Assert.AreEqual("",Read(_userodWas,false,x => x.IsAllSelected=true,x => x.ListClinicNumsLimit),"Empty: no limit.");
			Assert.AreEqual("other",Read(_userodWas,false,x => x.ClinicNumSelected=_clinicOther.ClinicNum,x => x.ListClinicNumsLimit));
			//Several clinics: hidden ones only where the box says "All (includes hidden)", as for everybody else
			Assert.AreEqual("none own",Read(_userodLimited,true,x => x.IsAllSelected=true,x => x.ListClinicNumsToShow));
			Assert.AreEqual("hidden none own",Read(_userodLimited,true,x => { x.IncludeHiddenInAll=true; x.IsAllSelected=true; },x => x.ListClinicNumsToShow));
			Assert.AreEqual("own",Read(_userodLimited,true,x => x.ClinicNumSelected=_clinicOwn.ClinicNum,x => x.ListClinicNumsToShow));
			Assert.AreEqual(Read(_userodWas,true,x => x.IsAllSelected=true,x => x.ListClinicNumsSelected),Read(_userodWas,true,x => x.IsAllSelected=true,x => x.ListClinicNumsToShow),
				"The same as before for everybody else.");
		}

		[TestMethod]
		public void ProcedureCodesReport_OffersTheUsersClinics_AndNoClinic() {
			string Read(Userod userod) {
				List<string> listTexts=new List<string>();
				Security.CurUser=userod;
				try {
					SetupBugKit.RunSta(() => {
						using FormRpProcCodes formRpProcCodes=new FormRpProcCodes();
						BindingFlags bindingFlags=BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
						typeof(FormRpProcCodes).GetMethod("FormRpProcCodes_Load",bindingFlags)!.Invoke(formRpProcCodes,new object?[] { null,EventArgs.Empty });
						OpenPmsDental.UI.ListBox listBoxClinics=(OpenPmsDental.UI.ListBox)typeof(FormRpProcCodes).GetField("listBoxClinics",bindingFlags)!.GetValue(formRpProcCodes)!;
						listTexts.AddRange(Enumerable.Range(0,listBoxClinics.Items.Count).Select(x => listBoxClinics.Items.GetTextShowingAt(x)));
					});
				}
				finally {
					Security.CurUser=_userodWas;
				}
				Assert.AreEqual("Default",listTexts[0]);
				return string.Join(" ",new[] { _clinicOwn,_clinicHidden,_clinicOther }.Where(x => listTexts.Contains(x.Abbr)).Select(x => x==_clinicOwn ? "own" : x==_clinicOther ? "other" : "hidden"));
			}
			Assert.AreEqual("own",Read(_userodLimited));
			Assert.AreEqual("own other",Read(_userodWas));
		}

		///<summary>The preference Enterprise Appointment Lists takes All away; what has no clinic is then a choice of its own.</summary>
		[TestMethod]
		public void AListWithoutAll_OffersTheUsersClinics_AndNoClinic() {
			string Read(Userod userod) {
				string result="";
				Security.CurUser=userod;
				try {
					SetupBugKit.RunSta(() => {
						using ComboBoxClinicPicker comboBoxClinicPicker=new ComboBoxClinicPicker { IncludeAll=true,IncludeUnassigned=true };
						comboBoxClinicPicker.SetWithoutAll();
						string Choice(long clinicNum) {
							comboBoxClinicPicker.IsNothingSelected=true;
							comboBoxClinicPicker.ClinicNumSelected=clinicNum;
							return string.Join(",",comboBoxClinicPicker.ListClinicNumsLimit);
						}
						List<Clinic> listClinics=(List<Clinic>)typeof(ComboBoxClinicPicker).GetField("_listClinics",BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(comboBoxClinicPicker)!;
						Dictionary<long,string> dictNames=new Dictionary<long,string> { [CLINIC_NUM_ALL]="all",[0]="none",[_clinicOwn.ClinicNum]="own",[_clinicHidden.ClinicNum]="hidden",
							[_clinicOther.ClinicNum]="other" };
						result=string.Join(" ",listClinics.Where(x => dictNames.ContainsKey(x.ClinicNum)).Select(x => dictNames[x.ClinicNum]+(Choice(x.ClinicNum)==x.ClinicNum.ToString() ? "" : "?"))
							.OrderBy(x => x,StringComparer.Ordinal));
					});
				}
				finally {
					Security.CurUser=_userodWas;
				}
				return result;
			}
			Assert.AreEqual("none own",Read(_userodLimited));
			Assert.AreEqual("none other own",Read(_userodWas));
		}

		[TestMethod]
		public void InsuranceVerificationList_OffersTheUsersClinics_AndNoClinic() {
			string Read(Userod userod) {
				List<string> listTexts=new List<string>();
				Security.CurUser=userod;
				try {
					SetupBugKit.RunSta(() => {
						using FormInsVerificationList formInsVerificationList=new FormInsVerificationList();
						BindingFlags bindingFlags=BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
						((List<long>)typeof(FormInsVerificationList).GetField("_listDefNumsVerifyRegionsFilter",bindingFlags)!.GetValue(formInsVerificationList)!).Add(-1);//every region
						typeof(FormInsVerificationList).GetMethod("FillClinicListBox",bindingFlags)!.Invoke(formInsVerificationList,new object?[] { Clinics.GetForUserod(userod) });
						OpenPmsDental.UI.ListBox listBox=(OpenPmsDental.UI.ListBox)typeof(FormInsVerificationList).GetField("listBoxVerifyClinics",bindingFlags)!.GetValue(formInsVerificationList)!;
						listTexts.AddRange(Enumerable.Range(0,listBox.Items.Count).Select(x => listBox.Items.GetTextShowingAt(x)));
					});
				}
				finally {
					Security.CurUser=_userodWas;
				}
				Dictionary<string,string> dictNames=new Dictionary<string,string> { ["All"]="all",[_clinicOwn.Abbr]="own",[_clinicOther.Abbr]="other",["Unassigned"]="none" };
				return string.Join(" ",listTexts.Where(x => dictNames.ContainsKey(x)).Select(x => dictNames[x]).OrderBy(x => x,StringComparer.Ordinal));
			}
			Assert.AreEqual("none own",Read(_userodLimited));
			Assert.AreEqual("all none other own",Read(_userodWas));
		}

		[TestMethod]
		public void RecurringCharges_OffersTheUsersClinics_AndNoClinic() {
			string Offered(Userod userod) {
				Dictionary<long,string> dictNames=new Dictionary<long,string> { [0]="none",[_clinicOwn.ClinicNum]="own",[_clinicHidden.ClinicNum]="hidden",[_clinicOther.ClinicNum]="other" };
				return string.Join(" ",FormCreditRecurringCharges.GetClinicsOffered(userod).Where(x => dictNames.ContainsKey(x.ClinicNum)).Select(x => dictNames[x.ClinicNum])
					.OrderBy(x => x,StringComparer.Ordinal));
			}
			Assert.AreEqual("none own",Offered(_userodLimited));
			Assert.AreEqual("none other own",Offered(_userodWas));
			List<Clinic> listClinics=FormCreditRecurringCharges.GetClinicsOffered(_userodLimited);
			Assert.IsNull(FormCreditRecurringCharges.GetClinicNumsToAsk(_userodLimited,listClinics),"All that the user may see, as the API has it.");
			CollectionAssert.AreEqual(new List<long> { 0,_clinicOwn.ClinicNum },FormCreditRecurringCharges.GetClinicNumsToAsk(_userodWas,listClinics));
		}
		#endregion What All stands for

		#region Appointments
		private long NewAppointment(long clinicNum,string fName,ApptStatus apptStatus,DateTime dateTime,ApptPriority apptPriority=ApptPriority.Normal) {
			return AppointmentT.CreateAppointment(NewPatNum(clinicNum,fName),dateTime,0,_provNum,clinicNum:clinicNum,aptStatus:apptStatus,priority:apptPriority).AptNum;
		}

		[TestMethod]
		public void UnscheduledList() {
			Check((clinicNum,fName) => NewAppointment(clinicNum,fName,ApptStatus.UnschedList,DateTime.Today.AddDays(-20)),
				x => Appointments.RefreshUnsched("date",0,0,false,x,"","",DateTime.Today.AddDays(-30),DateTime.Today).Select(y => y.AptNum));
		}

		[TestMethod]
		public void PlannedAppointmentTracker() {
			Check((clinicNum,fName) => NewAppointment(clinicNum,fName,ApptStatus.Planned,DateTime.Today.AddDays(-20)),
				x => Appointments.RefreshPlannedTracker("date",0,0,x,"","",DateTime.MinValue,DateTime.MinValue).Select(y => y.AptNum));
		}

		[TestMethod]
		public void AsapList() {
			Check((clinicNum,fName) => NewAppointment(clinicNum,fName,ApptStatus.Scheduled,DateTime.Today.AddDays(20),ApptPriority.ASAP),
				x => Appointments.RefreshASAP(0,0,x,new List<ApptStatus>()).Select(y => y.AptNum));
		}

		[TestMethod]
		public void ConfirmationList() {
			Check((clinicNum,fName) => NewAppointment(clinicNum,fName,ApptStatus.Scheduled,DateTime.Today.AddDays(2).AddHours(9)),
				x => Longs(Appointments.GetConfirmList(DateTime.Today.AddDays(1),DateTime.Today.AddDays(3),0,x,true,true,true,0,false),"AptNum"));
		}
		#endregion Appointments

		#region Recalls and reactivations
		private static void WithPref(PrefName prefName,string value,Action action) {
			string valueWas=PrefC.GetString(prefName);
			ScratchDb.SetPrefRaw(prefName.ToString(),value);
			try {
				action();
			}
			finally {
				ScratchDb.SetPrefRaw(prefName.ToString(),valueWas);
			}
		}

		[TestMethod]
		public void RecallList() {
			WithPref(PrefName.RecallTypesShowingInList,"",() => Check(
				(clinicNum,fName) => RecallT.CreateRecall(NewPatNum(clinicNum,fName),RecallTypes.GetDeepCopy().First().RecallTypeNum,DateTime.Today,new Interval(0,0,6,0)).RecallNum,
				x => Longs(Recalls.GetRecallList(DateTime.Today.AddDays(-1),DateTime.Today.AddDays(1),false,0,x,0,RecallListSort.DueDate,RecallListShowNumberReminders.All,-1),"RecallNum")));
		}

		private long NewCommTypeReactivation() {
			string value=CommItemTypeAuto.REACT.GetDescription(true);
			if(!Defs.GetDefsForCategory(DefCat.CommLogTypes,true).Any(x => x.ItemValue==value)) {
				DefT.CreateDefinition(DefCat.CommLogTypes,"Reactivation",value);
				Cache.Refresh(InvalidType.Defs);
			}
			return Commlogs.GetTypeAuto(CommItemTypeAuto.REACT);
		}

		private long NewPatNumToReactivate(long clinicNum,string fName) {
			Patient patient=PatientT.CreatePatient(clinicNum:clinicNum,lName:"Sample",fName:fName,priProvNum:_provNum);
			ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,DateTime.Today.AddYears(-3),provNum:_provNum,clinicNum:clinicNum);
			return patient.PatNum;
		}

		private static DataTable GetReactivations(List<long> listClinicNums) {
			return Reactivations.GetReactivationList(DateTime.MaxValue,DateTime.MinValue,false,false,false,0,listClinicNums,0,0,ReactivationListSort.LastSeen,RecallListShowNumberReminders.All);
		}

		[TestMethod]
		public void ReactivationList() {
			NewCommTypeReactivation();
			Check(NewPatNumToReactivate,x => Longs(GetReactivations(x),"PatNum"));
		}

		///<summary>A broken appointment of a coming day kept a patient off the list, although nobody expects them any more.</summary>
		[TestMethod]
		public void Reactivation_OnlyAScheduledAppointment_OrTodaysVisit_HidesThePatient() {
			NewCommTypeReactivation();
			string IsListed(ApptStatus apptStatus,DateTime dateTime) {
				long patNum=NewPatNumToReactivate(0,apptStatus.ToString());
				AppointmentT.CreateAppointment(patNum,dateTime,0,_provNum,aptStatus:apptStatus);
				return Longs(GetReactivations(new List<long>()),"PatNum").Contains(patNum) ? "listed" : "hidden";
			}
			DateTime dateTimeNext=DateTime.Today.AddDays(5).AddHours(9);
			DateTime dateTimeToday=DateTime.Today.AddHours(9);
			Assert.AreEqual("hidden",IsListed(ApptStatus.Scheduled,dateTimeNext));
			Assert.AreEqual("hidden",IsListed(ApptStatus.Scheduled,dateTimeToday));
			Assert.AreEqual("hidden",IsListed(ApptStatus.Complete,dateTimeToday));
			Assert.AreEqual("listed",IsListed(ApptStatus.Broken,dateTimeNext));
			Assert.AreEqual("listed",IsListed(ApptStatus.Broken,dateTimeToday));
			Assert.AreEqual("listed",IsListed(ApptStatus.UnschedList,dateTimeNext));
			Assert.AreEqual("listed",IsListed(ApptStatus.Scheduled,DateTime.Today.AddDays(-40)),"One in the past, never set complete.");
		}

		///<summary>Contacts of an earlier reactivation, before the patient came back, counted for ever.</summary>
		[TestMethod]
		public void Reactivation_OnlyContactsSinceThePatientWasLastSeenCount() {
			long commType=NewCommTypeReactivation();
			long patNum=NewPatNumToReactivate(0,"Contacts");
			DateTime dateSeen=DateTime.Today.AddYears(-3);
			void AddContact(DateTime dateTime) {
				Crud.CommlogCrud.Insert(new Commlog { PatNum=patNum,CommDateTime=dateTime,CommType=commType,Note="Called" });
			}
			string Contacts() {
				DataRow dataRow=GetReactivations(new List<long>()).Rows.Cast<DataRow>().Single(x => x["PatNum"].ToString()==patNum.ToString());
				DateTime dateLast=PIn.Date(dataRow["DateLastContacted"].ToString());
				return "list "+PIn.Int(dataRow["ContactedCount"].ToString())+(dateLast.Year<1880 ? "" : " "+(dateLast-dateSeen).TotalDays)+", letters "+Reactivations.GetNumReminders(patNum)
					+", edit window "+(Reactivations.GetDateLastContacted(patNum).Year<1880 ? "never" : ""+(Reactivations.GetDateLastContacted(patNum).Date-dateSeen).TotalDays);
			}
			AddContact(dateSeen.AddDays(-100));
			AddContact(dateSeen.AddDays(-50));
			Assert.AreEqual("list 0, letters 0, edit window never",Contacts());
			AddContact(dateSeen.AddDays(400));
			AddContact(dateSeen.AddDays(500));
			WithPref(PrefName.ReactivationContactInterval,"-1",() => WithPref(PrefName.ReactivationCountContactMax,"-1",() =>
				Assert.AreEqual("list 2 500, letters 2, edit window 500",Contacts())));
			//A missed visit since then is not one at which the patient was seen.
			Patient patient=Patients.GetPat(patNum);
			ProcedureT.CreateProcedure(patient,"D9986",ProcStat.C,"",0,dateSeen.AddDays(600),provNum:_provNum);
			WithPref(PrefName.ReactivationContactInterval,"-1",() => WithPref(PrefName.ReactivationCountContactMax,"-1",() =>
				Assert.AreEqual("list 2 500, letters 2, edit window 500",Contacts())));
		}
		#endregion Recalls and reactivations

		#region Payments
		private static long GetPayTypeShown(DefCat defCat) {
			return Defs.GetDefsForCategory(defCat,true).First(x => x.ItemValue=="").DefNum;
		}

		private static long NewClaimPayment(long clinicNum) {
			return Crud.ClaimPaymentCrud.Insert(new ClaimPayment { ClinicNum=clinicNum,CheckAmt=50,CheckDate=DateTime.Today,PayType=GetPayTypeShown(DefCat.InsurancePaymentType),
				CarrierName="Sample Dental",Note="" });
		}

		[TestMethod]
		public void InsurancePayments() {
			Check((clinicNum,fName) => NewClaimPayment(clinicNum),x => Longs(ClaimPayments.GetForDateRange(DateTime.Today,DateTime.Today,x,0),"ClaimPaymentNum"));
		}

		[TestMethod]
		public void NewDeposit() {
			Check((clinicNum,fName) => NewClaimPayment(clinicNum),
				x => ClaimPayments.GetForDeposit(DateTime.Today,x,new List<long> { GetPayTypeShown(DefCat.InsurancePaymentType) }).Select(y => y.ClaimPaymentNum));
			long payType=GetPayTypeShown(DefCat.PaymentTypes);
			Check((clinicNum,fName) => PaymentT.MakePayment(NewPatNum(clinicNum,fName),20,DateTime.Today,payType:payType,clinicNum:clinicNum).PayNum,
				x => Payments.GetForDeposit(DateTime.Today,x,new List<long> { payType }).Select(y => y.PayNum));
		}

		///<summary>A received claim whose payment is on no insurance check yet.</summary>
		private long NewClaimPaid(long clinicNum,string fName) {
			long patNum=NewPatNum(clinicNum,fName);
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("Sample Dental").CarrierNum);
			long insSubNum=InsSubT.CreateInsSub(patNum,insPlan.PlanNum).InsSubNum;
			long claimNum=Crud.ClaimCrud.Insert(new Claim { PatNum=patNum,ClinicNum=clinicNum,PlanNum=insPlan.PlanNum,InsSubNum=insSubNum,ClaimStatus="R",ClaimType="P",ProvTreat=_provNum,
				DateService=DateTime.Today.AddDays(-9),DateReceived=DateTime.Today });
			ClaimProcT.CreateClaimProc(patNum,0,insPlan.PlanNum,insSubNum,DateTime.Today.AddDays(-9),cps:ClaimProcStatus.Received,insPayAmt:40,claimNum:claimNum);
			//The clinic of the payment itself does not decide.
			DataCore.NonQ("UPDATE claimproc SET ClinicNum="+POut.Long(_clinicOther.ClinicNum)+" WHERE ClaimNum="+POut.Long(claimNum));
			return claimNum;
		}

		[TestMethod]
		public void InsurancePaymentFix_ByTheClinicOfTheClaim() {
			Check(NewClaimPaid,x => Claims.GetInsPayNotAttachedForFixTool().Select(y => y.ClaimNum));
		}

		///<summary>With "All" one without a matched claim is of no clinic. With one clinic selected it is left out, as before.</summary>
		[TestMethod]
		public void Eras_WithoutAMatchedClaimToo() {
			long NewEra(long claimNum) {
				long etransNum=Crud.EtransCrud.Insert(new Etrans { DateTimeTrans=DateTime.Today.AddHours(8),Etype=EtransType.ERA_835 });
				Crud.Etrans835Crud.Insert(new Etrans835 { EtransNum=etransNum,PayerName="Sample Dental",Status=X835Status.Unprocessed });
				if(claimNum!=0) {
					Crud.Etrans835AttachCrud.Insert(new Etrans835Attach { EtransNum=etransNum,ClaimNum=claimNum,ClpSegmentIndex=3,DateTimeEntry=DateTime.Today });
				}
				return etransNum;
			}
			List<long> Read(List<long> listClinicNums,bool isAll,bool showStatusAndClinics) {
				return EtransL.GetEraDataFiltered(showStatusAndClinics,new List<X835Status>(),listClinicNums,"","",DateTime.Today,DateTime.Today,"","","",false,isAll).ListEtrans
					.Select(x => x.EtransNum).ToList();
			}
			long etransNumUnmatched=NewEra(0);
			foreach(bool showStatusAndClinics in new[] { true,false }) {
				Check((clinicNum,fName) => NewEra(NewClaimPaid(clinicNum,fName)),x => {
					List<long> listEtransNums=Read(new List<long>(),true,showStatusAndClinics);
					Assert.IsTrue(listEtransNums.Contains(etransNumUnmatched));
					return listEtransNums;
				});
			}
			Assert.IsFalse(Read(new List<long> { _clinicOwn.ClinicNum },false,true).Contains(etransNumUnmatched));
		}
		#endregion Payments

		#region Referrals and medical labs
		[TestMethod]
		public void Referrals_OfOtherClinicsOnly() {
			long NewReferral(params long[] arrayClinicNums) {
				long referralNum=Crud.ReferralCrud.Insert(new Referral { LName="Sample",FName="Robin" });
				foreach(long clinicNum in arrayClinicNums) {
					Crud.ReferralClinicLinkCrud.Insert(new ReferralClinicLink { ReferralNum=referralNum,ClinicNum=clinicNum });
				}
				return referralNum;
			}
			long referralNumOwn=NewReferral(_clinicOwn.ClinicNum);
			long referralNumBoth=NewReferral(_clinicOwn.ClinicNum,_clinicOther.ClinicNum);
			long referralNumOther=NewReferral(_clinicOther.ClinicNum);
			long referralNumNone=NewReferral();
			List<long> listReferralNumsOther=ReferralClinicLinks.GetReferralNumsOfOtherClinics(Clinics.GetClinicNumsOfAll(_userodLimited));
			Assert.IsTrue(listReferralNumsOther.Contains(referralNumOther));
			CollectionAssert.AreEqual(new List<long>(),listReferralNumsOther.Intersect(new[] { referralNumOwn,referralNumBoth,referralNumNone }).ToList());
		}

		///<summary>A lab is of the clinic that has its account number. A clinic without a number has none: it showed the labs of all.</summary>
		[TestMethod]
		public void MedicalLabs_OfAClinicWithoutAnAccountNumber_AreNone() {
			string account=(DateTime.Now.Ticks%100000000).ToString();
			DataCore.NonQ("UPDATE clinic SET MedLabAccountNum='"+account+"' WHERE ClinicNum="+POut.Long(_clinicOther.ClinicNum));
			Clinics.RefreshCache();
			long NewLab(string patAccountNum) {
				string specimen="S"+Guid.NewGuid().ToString("N").Substring(0,10);
				return Crud.MedLabCrud.Insert(new MedLab { PatNum=NewPatNum(0,"Lab"),ProvNum=_provNum,PatAccountNum=patAccountNum,SpecimenID=specimen,DateTimeReported=DateTime.Today.AddHours(8),
					ResultStatus=ResultStatus.F });
			}
			long medLabNumOther=NewLab(account);
			long medLabNumNone=NewLab("7");
			string Shown(params Clinic[] arrayClinics) {
				List<long> listMedLabNums=MedLabs.GetOrdersForPatient(null,false,false,DateTime.Today,DateTime.Today,arrayClinics.Select(x => Clinics.GetClinic(x.ClinicNum)??x).ToList()).Select(x => x.MedLabNum).ToList();
				return (listMedLabNums.Contains(medLabNumOther) ? "other " : "")+(listMedLabNums.Contains(medLabNumNone) ? "none" : "");
			}
			Assert.AreEqual("",Shown(_clinicOwn));
			Assert.AreEqual("other ",Shown(_clinicOwn,_clinicOther));
			Assert.AreEqual("none",Shown(_clinicOwn,new Clinic()));
			Assert.AreEqual("other none",Shown(_clinicOther,new Clinic()));
		}

		///<summary>An account number with a letter gave an error in place of the list, and one that begins with 0 found the same number without it.</summary>
		[TestMethod]
		public void MedicalLabs_AnAccountNumberIsAText() {
			string number=(DateTime.Now.Ticks%100000000).ToString();
			long NewLab(string patAccountNum) {
				return Crud.MedLabCrud.Insert(new MedLab { PatNum=NewPatNum(0,"Lab"),ProvNum=_provNum,PatAccountNum=patAccountNum,SpecimenID="S"+Guid.NewGuid().ToString("N").Substring(0,10),
					DateTimeReported=DateTime.Today.AddHours(8),ResultStatus=ResultStatus.F });
			}
			foreach(string account in new[] { "A'B"+number,"0"+number }) {
				DataCore.NonQ("UPDATE clinic SET MedLabAccountNum='"+POut.String(account)+"' WHERE ClinicNum="+POut.Long(_clinicOther.ClinicNum));
				Clinics.RefreshCache();
				long medLabNum=NewLab(account);
				long medLabNumLike=NewLab(number);
				string Shown(Clinic clinic) {
					List<long> listMedLabNums=MedLabs.GetOrdersForPatient(null,false,false,DateTime.Today,DateTime.Today,new List<Clinic> { clinic }).Select(x => x.MedLabNum).ToList();
					return listMedLabNums.Contains(medLabNum)+" "+listMedLabNums.Contains(medLabNumLike);
				}
				Assert.AreEqual("True False",Shown(Clinics.GetClinic(_clinicOther.ClinicNum)),account);
				Assert.AreEqual("False True",Shown(new Clinic()),account);
			}
		}
		#endregion Referrals and medical labs

		#region Reports whose All took every clinic
		[TestMethod]
		public void BrokenAppointmentsReport() {
			long number=0;
			string lName=SetupBugKit.NewName("Broken");
			Check((clinicNum,fName) => {
				Patient patient=PatientT.CreatePatient(clinicNum:clinicNum,lName:lName,fName:(++number).ToString(),priProvNum:_provNum);
				AppointmentT.CreateAppointment(patient.PatNum,DateTime.Today.AddHours(9),0,_provNum,clinicNum:clinicNum,aptStatus:ApptStatus.Broken);
				return number;
			},x => RpBrokenAppointments.GetBrokenApptTable(DateTime.Today,DateTime.Today,new List<long>(),new List<long> { _clinicOwn.ClinicNum },new List<long>(),BrokenApptProcedure.None,true,
				false,true,false,true).Rows.Cast<DataRow>().Select(y => y["Patient"].ToString()!).Where(y => y.StartsWith(lName,StringComparison.Ordinal)).Select(y => PIn.Long(y.Split(',')[1].Trim())));
		}

		[TestMethod]
		public void ProviderPayrollReport() {
			Check((clinicNum,fName) => {
				Patient patient=PatientT.CreatePatient(clinicNum:clinicNum,lName:"Sample",fName:fName,priProvNum:_provNum);
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,DateTime.Today,provNum:_provNum,clinicNum:clinicNum);
				DataCore.NonQ("UPDATE procedurelog SET DateComplete="+POut.Date(DateTime.Today)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				return patient.PatNum;
			},x => Longs(RpProdInc.GetProviderPayrollDataSet(DateTime.Today,DateTime.Today,new List<Provider>(),new List<Clinic> { _clinicOwn },true,true).Tables["tableProduction"]!,"PatNum"));
		}

		[TestMethod]
		public void TreatmentPresentationReport() {
			Dictionary<string,long> dictUserNums=new Dictionary<string,long>();
			Check((clinicNum,fName) => {
				Patient patient=PatientT.CreatePatient(clinicNum:clinicNum,lName:"Sample",fName:fName,priProvNum:_provNum);
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.TP,"",100,DateTime.Today,provNum:_provNum,clinicNum:clinicNum);
				Userod userod=UserodT.CreateUser();//one presenter for each, to know the rows by
				dictUserNums[userod.UserName]=userod.UserNum;
				long treatPlanNum=Crud.TreatPlanCrud.Insert(new TreatPlan { PatNum=patient.PatNum,DateTP=DateTime.Today,TPStatus=TreatPlanStatus.Saved,UserNumPresenter=userod.UserNum,Heading="Sample" });
				Crud.ProcTPCrud.Insert(new ProcTP { TreatPlanNum=treatPlanNum,PatNum=patient.PatNum,ProcNumOrig=procedure.ProcNum,ProcCode="Z7411",Descript="Sample" });
				return userod.UserNum;
			},x => RpTreatPlanPresentationStatistics.GetTreatPlanPresentationStatistics(DateTime.Today,DateTime.Today,true,true,true,true,true,true,new List<long>(),
				new List<long> { 0,_clinicOwn.ClinicNum }).Rows.Cast<DataRow>().Select(y => dictUserNums.TryGetValue(y["Presenter"].ToString()!,out long userNum) ? userNum : -1));
		}

		[TestMethod]
		public void CustomAgingReport() {
			Check((clinicNum,fName) => {
				Patient patient=PatientT.CreatePatient(clinicNum:clinicNum,lName:"Sample",fName:fName,priProvNum:_provNum);
				ProcedureT.CreateProcedure(patient,"Z7411",ProcStat.C,"",100,DateTime.Today.AddDays(-5),provNum:_provNum,clinicNum:clinicNum);
				return patient.PatNum;
			},x => RpCustomAging.GetAgingList(new AgingOptions { DateAsOf=DateTime.Today,AgeAccount=AgeOfAccount.Any,AgingInc=AgingOptions.AgingInclude.ProcedureFees,
				FamGroup=AgingOptions.FamilyGrouping.Family,NegativeBalOptions=AgingOptions.NegativeBalAgingOptions.Exclude,WriteoffOptions=PPOWriteoffDateCalc.InsPayDate }).Select(y => y.Pat.PatNum));
		}
		#endregion Reports whose All took every clinic
	}
}
