// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): each report that is read through the OpenPMS API prints the same page and writes the same file as the one that is read from the database, over the
// same rows. Through the windows, on this run's scratch database, with made-up rows; the API's answers are those of the stand-in.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;
using UnitTestsCore;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace BPROCTests {
	[TestClass]
	public class ReportsByApiDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>No other test of this project has payments on it: the Payments report is of everybody.</summary>
		private static readonly DateTime DATE=new DateTime(2002,8,14);
		private bool _isClinicsOnWas;
		private bool _isPatNumShownWas;
		private readonly List<(string report,ReportRunRequest reportRunRequest)> _listAsked=new List<(string,ReportRunRequest)>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			ReportsByApiDbTestsBase.ClearRows();
			_isClinicsOnWas=PrefC.HasClinicsEnabled;
			_isPatNumShownWas=PrefC.GetBool(PrefName.ReportsShowPatNum);
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => throw new AssertFailedException("The API was asked.");
		}

		[TestCleanup]
		public void TestCleanup() {
			ReportRuns.FuncAnswerOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			if(ProcDb.SkipReason==null) {
				Prefs.UpdateBool(PrefName.EasyNoClinics,!_isClinicsOnWas);
				Prefs.UpdateBool(PrefName.ReportsShowPatNum,_isPatNumShownWas);
			}
		}

		private static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		private void AnswersWith(Func<ReportRunRequest,JsonObject> funcAnswer) {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => {
				_listAsked.Add((report,reportRunRequest));
				return ReportStandIn.ToRun(funcAnswer(reportRunRequest));
			};
		}

		///<summary>The report's window, its choices, OK: what the page that opens prints and exports, and its title bar.</summary>
		private static (string file,string pages,string title) RunReport(Func<Form> funcNew,string load,Action<Form> actionChoose) {
			(string file,string pages,string title) printed=("","","");
			List<string> listTexts=WindowRig.Run(() => {
				using Form form=funcNew();
				WindowRig.Call(form,load);
				actionChoose(form);
				WindowRig.Call(form,"butOK_Click");
			},formOpen => {
				if(formOpen is FormReportComplex) {
					(string file,string pages)=ReportPages.PrintSubmitted(WindowRig.Get<ReportComplex>(formOpen,"_myReport"));
					printed=(file,pages,formOpen.Text);
				}
				return false;
			});
			Assert.AreNotEqual("",printed.pages,string.Join(" | ",listTexts));
			return printed;
		}

		private static void AssertSame((string file,string pages,string title) printedDb,(string file,string pages,string title) printedApi) {
			Assert.AreEqual(printedDb.file,printedApi.file);
			Assert.AreEqual(printedDb.pages,printedApi.pages);
			Assert.IsFalse(printedDb.title.Contains("as of"),printedDb.title);
			StringAssert.Contains(printedApi.title,"as of 12/28/2026");
		}

		private static void Check(Form form,string box,bool isChecked=true) {
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,box).Checked=isChecked;
		}

		#region Payments
		[TestMethod]
		public void Payments_ThePageAndTheFile_AreTheSame() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			Clinic clinic=ClinicT.CreateClinic(Unique("Main "));
			Clinic clinicHidden=ClinicT.CreateClinic(Unique("Old "),isHidden:true);
			long provNum=ProviderT.CreateProvider(Unique("p"));
			long provNumOther=ProviderT.CreateProvider(Unique("q"));
			Providers.RefreshCache();
			Clinics.RefreshCache();
			long payTypeCheck=DefT.CreateDefinition(DefCat.PaymentTypes,Unique("Check ")).DefNum;
			long payTypeCard=DefT.CreateDefinition(DefCat.PaymentTypes,Unique("Card ")).DefNum;
			long payTypeIns=DefT.CreateDefinition(DefCat.InsurancePaymentType,Unique("EFT ")).DefNum;
			long payGroup=DefT.CreateDefinition(DefCat.ClaimPaymentGroups,Unique("Group ")).DefNum;
			string lName=Unique("Sampleton");
			Patient patientA=PatientT.CreatePatient(lName:lName,fName:"Alex",middleI:"Q");
			Patient patientB=PatientT.CreatePatient(lName:lName,fName:"Blake");
			DataCore.NonQ("UPDATE patient SET MiddleI=NULL WHERE PatNum="+POut.Long(patientB.PatNum));//as in old rows
			string nameA=lName+", Alex Q";
			string nameB=lName+", Blake ";
			long Pay(Patient patient,long payType,DateTime date,double amount,long provNumSplit,long clinicNum,string checkNum="",bool isOnline=false,double merchantFee=0) {
				Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,amount,date,payType:payType);
				if(amount!=0) {
					PaySplitT.CreateSplit(clinicNum,patient.PatNum,payment.PayNum,0,date,0,provNumSplit,amount,0,datePay:date);
				}
				DataCore.NonQ("UPDATE payment SET CheckNum='"+POut.String(checkNum)+"',MerchantFee="+POut.Double(merchantFee)+",ProcessStatus="+POut.Int((int)(isOnline ? ProcessStat.OnlineProcessed : ProcessStat.OfficeProcessed))
					+",PaymentSource="+POut.Int((int)(isOnline ? CreditCardSource.PayConnect : CreditCardSource.None))+" WHERE PayNum="+POut.Long(payment.PayNum));
				return payment.PayNum;
			}
			//Online: the first and the last by number are cards, with a check between them. Each type is one group all the same.
			long payOnlineCard=Pay(patientA,payTypeCard,DATE,100.05,provNum,clinic.ClinicNum,isOnline:true,merchantFee:2.5);
			long payOnlineCheck=Pay(patientB,payTypeCheck,DATE,30,provNumOther,0,isOnline:true);
			long payOnlineCard2=Pay(patientB,payTypeCard,DATE.AddDays(1),12.4,provNum,clinicHidden.ClinicNum,isOnline:true);
			long payCheck=Pay(patientA,payTypeCheck,DATE,1250,provNum,clinicHidden.ClinicNum,"1021");
			long payTransfer=PaymentT.MakePaymentNoSplits(patientB.PatNum,0,DATE,payType:0).PayNum;
			PaySplitT.CreateSplit(clinic.ClinicNum,patientB.PatNum,payTransfer,0,DATE,0,provNum,-15,0,datePay:DATE);
			PaySplitT.CreateSplit(clinic.ClinicNum,patientB.PatNum,payTransfer,0,DATE,0,provNumOther,15,0,datePay:DATE);
			//One check for two patients.
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Example Mutual ")).CarrierNum);
			ClaimPayment claimPayment=ClaimPaymentT.CreateClaimPayment(DATE,300,"EFT-7","","","",DATE,payTypeIns,payGroup,0);
			foreach((Patient patient,double amount) in new[] { (patientA,180.25),(patientB,119.75) }) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",300,DATE.AddDays(-20),provNum:provNum);
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,0,DATE.AddDays(-20),cps:ClaimProcStatus.Received,insPayAmt:amount);
				DataCore.NonQ("UPDATE claimproc SET InsPayAmt="+POut.Double(amount)+",DateCP="+POut.Date(DATE)+",ProvNum="+POut.Long(provNum)+",ClinicNum="+POut.Long(clinic.ClinicNum)
					+",ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum)+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			}
			void Choose(Form form) {
				WindowRig.Get<MonthCalendarOD>(form,"date1").SelectionStart=DATE;
				WindowRig.Get<MonthCalendarOD>(form,"date2").SelectionStart=DATE.AddDays(1);
				foreach(string box in new[] { "checkAllProv","checkAllClin","checkPatientTypes","checkInsuranceTypes","checkAllClaimPayGroups","checkShowProvSeparate","checkUnearned","checkShowMerchantFees",
					"checkShowOnlinePatientPaymentsSeparately" })
				{
					Check(form,box);
				}
			}
			(string file,string pages,string title) printedDb=RunReport(() => new FormRpPaySheet(),"FormPaymentSheet_Load",Choose);
			StringAssert.Contains(printedDb.file,nameB.TrimEnd()+"*\t");
			Assert.AreEqual(3,printedDb.file.Split("\r\n").Count(x => x==Defs.GetName(DefCat.PaymentTypes,payTypeCard) || x==Defs.GetName(DefCat.PaymentTypes,payTypeCheck)),
				"Checks at the office, checks online and cards online: each type once in a table.\r\n"+printedDb.file);
			ReportStandInTable tableIns=new ReportStandInTable("InsurancePayments","PayType","Date:Date","Carrier:Text","PatNum:Patient","Patient:Text","PatientCount:Count","ProvNums:Provider:List","ClinicNum:Clinic",
				"CheckNum:Text","Amount:Money:Sum","PayType:Definition","ClaimPaymentNum:ClaimPayment");
			tableIns.Add(DATE,Carriers.GetCarrier(insPlan.CarrierNum).CarrierName,null,nameB,2,new[] { provNum },clinic.ClinicNum,"EFT-7",300m,payTypeIns,claimPayment.ClaimPaymentNum);
			ReportStandInTable MakeTable(string key) => new ReportStandInTable(key,"PayType","Date:Date","PatNum:Patient","Patient:Text","ProvNums:Provider:List","ClinicNum:Clinic","CheckNum:Text","MerchantFee:Money:Sum",
				"Amount:Money:Sum","AmountAfterFee:Money:Sum","IsFee:YesNo","PayType:Definition","PayNum:Payment");
			ReportStandInTable tablePat=MakeTable("PatientPayments");
			tablePat.Add(DATE,patientB.PatNum,nameB,new[] { provNum },clinic.ClinicNum,"",0m,-15m,-15m,false,null,payTransfer);
			tablePat.Add(DATE,patientB.PatNum,nameB,new[] { provNumOther },clinic.ClinicNum,"",0m,15m,15m,false,null,payTransfer);
			tablePat.Add(DATE,patientA.PatNum,nameA,new[] { provNum },clinicHidden.ClinicNum,"1021",0m,1250m,1250m,false,payTypeCheck,payCheck);
			ReportStandInTable tableOnline=MakeTable("OnlinePayments");
			tableOnline.Add(DATE,patientB.PatNum,nameB,new[] { provNumOther },null,"",0m,30m,30m,false,payTypeCheck,payOnlineCheck);
			tableOnline.Add(DATE,patientA.PatNum,nameA,new[] { provNum },clinic.ClinicNum,"",0m,100.05m,100.05m,false,payTypeCard,payOnlineCard);
			tableOnline.Add(DATE,patientA.PatNum,nameA,new long[0],null,"",2.5m,0m,2.5m,true,payTypeCard,payOnlineCard);
			tableOnline.Add(DATE.AddDays(1),patientB.PatNum,nameB,new[] { provNum },clinicHidden.ClinicNum,"",0m,12.4m,12.4m,false,payTypeCard,payOnlineCard2);
			AnswersWith(reportRunRequest => {
				JsonObject jsonObject=ReportStandIn.MakeRun("Payments",new[] { tableIns,tablePat,tableOnline });
				ReportStandIn.AddTotal(jsonObject,"AllPayments",tableIns.Sum("Amount")+tablePat.Sum("Amount")+tableOnline.Sum("Amount"));
				ReportStandIn.AddTotal(jsonObject,"AllMerchantFees",2.5m);
				ReportStandIn.AddTotal(jsonObject,"AllPaymentsAfterFees",tableIns.Sum("Amount")+tablePat.Sum("AmountAfterFee")+tableOnline.Sum("AmountAfterFee"));
				return jsonObject;
			});
			AssertSame(printedDb,RunReport(() => new FormRpPaySheet(),"FormPaymentSheet_Load",Choose));
			(string report,ReportRunRequest reportRunRequest)=_listAsked.Single();
			Assert.AreEqual("Payments",report);
			Assert.AreEqual(DateOnly.FromDateTime(DATE),reportRunRequest.DateFrom);
			Assert.AreEqual(DateOnly.FromDateTime(DATE.AddDays(1)),reportRunRequest.DateTo);
			Assert.IsNull(reportRunRequest.ProvNums,"All");
			Assert.IsNull(reportRunRequest.ClinicNums,"All");
			Assert.AreEqual("{\"ByPatient\":false,\"ByProvider\":true,\"IncludeUnearned\":true,\"IncludeHiddenUnearned\":false,\"OnlineSeparately\":true,\"MerchantFees\":true}",reportRunRequest.Options!.Value.GetRawText());
		}

		///<summary>The answer has them by number, the database's own list by abbreviation.</summary>
		[TestMethod]
		public void Payments_SeveralProvidersOfOnePayment_AreInTheOrderOfTheAlphabet() {
			long provNumLast=ProviderT.CreateProvider(Unique("z"));
			long provNumFirst=ProviderT.CreateProvider(Unique("a"));
			Providers.RefreshCache();
			ReportStandInTable tableIns=new ReportStandInTable("InsurancePayments","PayType","Date:Date","Carrier:Text","PatNum:Patient","Patient:Text","PatientCount:Count","ProvNums:Provider:List","ClinicNum:Clinic",
				"CheckNum:Text","Amount:Money:Sum","PayType:Definition","ClaimPaymentNum:ClaimPayment");
			tableIns.Add(DATE,"Example Mutual",null,"Sampleton, Alex",1,new[] { provNumLast,provNumFirst },null,"EFT-8",20m,null,1);
			ReportStandInTable tablePat=new ReportStandInTable("PatientPayments","PayType","Date:Date","PatNum:Patient","Patient:Text","ProvNums:Provider:List","ClinicNum:Clinic","CheckNum:Text","MerchantFee:Money:Sum",
				"Amount:Money:Sum","AmountAfterFee:Money:Sum","IsFee:YesNo","PayType:Definition","PayNum:Payment");
			AnswersWith(reportRunRequest => {
				JsonObject jsonObject=ReportStandIn.MakeRun("Payments",new[] { tableIns,tablePat });
				ReportStandIn.AddTotal(jsonObject,"AllPayments",20m);
				return jsonObject;
			});
			(string file,string pages,string title) printed=RunReport(() => new FormRpPaySheet(),"FormPaymentSheet_Load",form => {
				foreach(string box in new[] { "checkShowProvSeparate","checkShowMerchantFees","checkShowOnlinePatientPaymentsSeparately" }) {
					Check(form,box,false);
				}
			});
			StringAssert.Contains(printed.file,Providers.GetAbbr(provNumFirst)+","+Providers.GetAbbr(provNumLast));
		}

		[TestMethod]
		public void Payments_TheChoicesAreAsked_AndARefusalIsSaid_WithoutAPage() {
			long payType=DefT.CreateDefinition(DefCat.PaymentTypes,Unique("Check ")).DefNum;
			long provNum=ProviderT.CreateProvider(Unique("p"));
			Providers.RefreshCache();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => {
				_listAsked.Add((report,reportRunRequest));
				throw new ApiException("runReport",200,"timed_out","","The report took too long and was stopped.");
			};
			bool isPage=false;
			List<string> listTexts=WindowRig.Run(() => {
				using Form form=new FormRpPaySheet();
				WindowRig.Call(form,"FormPaymentSheet_Load");
				Check(form,"checkAllProv",false);
				OpenPmsDental.UI.ListBox listProv=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv");
				listProv.SelectedIndices.Clear();
				listProv.SetSelected(WindowRig.Get<List<Provider>>(form,"_listProviders").FindIndex(x => x.ProvNum==provNum));
				listProv.SetSelected(0);//Unearned
				Check(form,"checkPatientTypes",false);
				OpenPmsDental.UI.ListBox listPatientTypes=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listPatientTypes");
				listPatientTypes.SetSelected(WindowRig.Get<List<Def>>(form,"_listPayDefs").FindIndex(x => x.DefNum==payType));
				Check(form,"checkInsuranceTypes",false);
				Check(form,"checkAllClaimPayGroups",false);
				WindowRig.Call(form,"butOK_Click");
				Assert.AreNotEqual(DialogResult.OK,form.DialogResult,"The window stays, to choose something else.");
			},formOpen => {
				isPage|=formOpen is FormReportComplex;
				return false;
			});
			Assert.IsFalse(isPage);
			Assert.IsTrue(listTexts.Any(x => x.Contains("took too long")),string.Join(" | ",listTexts));
			ReportRunRequest reportRunRequestAsked=_listAsked.Single().reportRunRequest;
			CollectionAssert.AreEquivalent(new[] { 0,provNum },reportRunRequestAsked.ProvNums);
			StringAssert.StartsWith(reportRunRequestAsked.Options!.Value.GetRawText(),"{\"InsurancePaymentTypes\":[],\"PatientPaymentTypes\":["+payType+"],","No insurance payments, and no groups of them.");
		}
		#endregion Payments

		#region Aging of A/R
		[TestMethod]
		public void AgingOfAR_ThePageAndTheFile_AreTheSame_WithAndWithoutTheWriteOffs() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			Prefs.UpdateBool(PrefName.ReportsShowPatNum,true);
			Def defBillingType=DefT.CreateDefinition(DefCat.BillingTypes,Unique("Billing "));
			string lName=Unique("Sampleton");
			long provNum=ProviderT.CreateProvider(Unique("p"));
			Providers.RefreshCache();
			Dictionary<string,Patient> dictPatients=new Dictionary<string,Patient>();
			foreach((string fName,string middleI) in new[] { ("Alex","Q"),("Blake","R") }) {
				dictPatients[lName+", "+fName+" "+middleI]=PatientT.CreatePatient(lName:lName,fName:fName,middleI:middleI,priProvNum:provNum,billingType:defBillingType.DefNum);
			}
			Patient patientA=dictPatients.Values.First();
			ProcedureT.CreateProcedure(patientA,"D1110",ProcStat.C,"",100.1,DateTime.Today.AddDays(-45),provNum:provNum);
			ProcedureT.CreateProcedure(patientA,"D2740",ProcStat.C,"",1250,DateTime.Today.AddDays(-5),provNum:provNum);
			Payment payment=PaymentT.MakePaymentNoSplits(patientA.PatNum,10,DateTime.Today.AddDays(-3));
			PaySplitT.CreateSplit(0,patientA.PatNum,payment.PayNum,0,DateTime.Today.AddDays(-3),0,provNum,10,0,datePay:DateTime.Today.AddDays(-3));
			AdjustmentT.MakeAdjustment(dictPatients.Values.Last().PatNum,-20,DateTime.Today,DateTime.Today,provNum:provNum);
			foreach(bool isWriteOffAged in new[] { false,true }) {
				void Choose(Form form) {
					Check(form,"checkIncludeNeg");
					Check(form,"checkHasDateLastPay");
					Check(form,"checkAgeWriteoffs",isWriteOffAged);
					Check(form,"checkBillTypesAll",false);
					OpenPmsDental.UI.ListBox listBillType=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBillType");
					listBillType.SelectedIndices.Clear();
					listBillType.SetSelected(WindowRig.Get<List<Def>>(form,"_listBillingTypeDefs").FindIndex(x => x.DefNum==defBillingType.DefNum));
				}
				ApiRouting.FuncIsReadRoutedOverride=null;
				(string file,string pages,string title) printedDb=RunReport(() => new FormRpAging(),"FormRpAging_Load",Choose);
				StringAssert.Contains(printedDb.file,patientA.PatNum+" - "+dictPatients.Keys.First()+"\t");
				Assert.AreEqual(!isWriteOffAged,printedDb.file.Contains("'-W/O"),"With none, and aged, there is no column.");
				//The figures are the service's; here they are what the query says.
				DataTable dataTable=RpAging.GetAgingTable(new RpAgingParamObject { IsIncludeNeg=true,HasDateLastPay=true,IsWoAged=isWriteOffAged,IsInsPayWoCombined=false,
					ListBillTypes=new List<long> { defBillingType.DefNum } });
				Assert.AreEqual(2,dataTable.Rows.Count);
				List<string> listColumns=new List<string> { "PatNum:Patient","Patient:Text","Bal0To30:Money:Sum","Bal31To60:Money:Sum","Bal61To90:Money:Sum","BalOver90:Money:Sum","BalTotal:Money:Sum",
					"InsWriteOffEst:Money:Sum","InsPayEst:Money:Sum","PatientPortion:Money:Sum","DateLastPay:Date" };
				List<string> listNames=new List<string> { "","","Bal_0_30","Bal_31_60","Bal_61_90","BalOver90","BalTotal","InsWoEst","InsPayEst","$pat","DateLastPay" };
				if(isWriteOffAged) {
					listColumns.RemoveAt(7);
					listNames.RemoveAt(7);
				}
				ReportStandInTable reportStandInTable=new ReportStandInTable("Balances","",listColumns.ToArray());
				foreach(DataRow row in dataTable.Rows) {
					string name=row["patName"].ToString()!.Split(" - ")[1];
					DateTime dateLastPay=PIn.Date(row["DateLastPay"].ToString());
					reportStandInTable.Add(listNames.Select((x,i) => {
						object? value=i==0 ? dictPatients[name].PatNum : i==1 ? name : x=="DateLastPay" ? dateLastPay : (object)PIn.Decimal(row[x].ToString());
						return x=="DateLastPay" && dateLastPay.Year<1880 ? null : value;
					}).ToArray());
				}
				_listAsked.Clear();
				AnswersWith(reportRunRequest => ReportStandIn.MakeRun("AgingAR",new[] { reportStandInTable }));
				AssertSame(printedDb,RunReport(() => new FormRpAging(),"FormRpAging_Load",Choose));
				(string report,ReportRunRequest reportRunRequest)=_listAsked.Single();
				Assert.AreEqual("AgingAR",report);
				Assert.AreEqual(DateOnly.FromDateTime(DateTime.Today),reportRunRequest.AsOf);
				Assert.IsNull(reportRunRequest.ClinicNums,"Clinics are off.");
				Assert.AreEqual("{\"ByFamily\":true,\"Age\":\"Any\",\"Credits\":\"Include\",\"InsuranceWithoutBalance\":\"Exclude\",\"ExcludeInactive\":false,\"ExcludeArchived\":false,\"ExcludeBadAddress\":false,"
					+"\"BillingTypes\":["+defBillingType.DefNum+"],\"AgeWriteOffs\":"+(isWriteOffAged ? "true" : "false")+",\"AgePayPlanPayments\":false,\"ExcludeIncomeTransfers\":false,\"LastPaymentDate\":true}",
					reportRunRequest.Options!.Value.GetRawText());
			}
		}
		#endregion Aging of A/R

		#region Outstanding Insurance Claims
		private static readonly string[] _arrayClaimColumns=new[] { "ClaimNum:Claim","CarrierNum:Carrier","Carrier:Text","CarrierPhone:Text","ClaimType:Text","UserNum:User","PatNum:Patient","Patient:Text","PatientBirthdate:Date",
			"ClinicNum:Clinic","DateService:Date","DateSent:Date","DateSentOrig:Date","TrackingDefNum:Definition","TrackingDate:Date","TrackingErrorDefNum:Definition","SuppressedUntil:Date","Amount:Money:Sum",
			"GroupNum:Text","GroupName:Text","Subscriber:Text","SubscriberBirthdate:Date","SubscriberID:Text" };

		///<summary>The claims as the service answers them, from the rows.</summary>
		private static JsonObject MakeClaims(IEnumerable<Claim> claims,bool isMasked=false) {
			ReportStandInTable reportStandInTable=new ReportStandInTable("Claims","",_arrayClaimColumns.Select(x => isMasked && x.Contains("Birthdate") ? x+":Masked" : x).ToArray());
			foreach(Claim claim in claims) {
				Patient patient=Patients.GetPat(claim.PatNum);
				InsPlan insPlan=InsPlans.GetPlan(claim.PlanNum,null);
				Carrier carrier=Carriers.GetCarrier(insPlan.CarrierNum);
				InsSub insSub=InsSubs.GetOne(claim.InsSubNum);
				Patient patientSub=Patients.GetPat(insSub.Subscriber);
				reportStandInTable.Add(claim.ClaimNum,carrier.CarrierNum,carrier.CarrierName,carrier.Phone,claim.ClaimType,null,patient.PatNum,patient.LName+", "+patient.FName+" "+patient.MiddleI,
					isMasked ? (DateTime?)null : patient.Birthdate,null,claim.DateService,claim.DateSent,claim.DateSentOrig,null,null,null,null,(decimal)claim.ClaimFee,insPlan.GroupNum,insPlan.GroupName,
					patientSub.LName+", "+patientSub.FName,isMasked ? (DateTime?)null : patientSub.Birthdate,insSub.SubscriberID);
			}
			return ReportStandIn.MakeRun("OutstandingInsClaims",new[] { reportStandInTable });
		}

		///<summary>The window with these columns, two of them birth dates, which its default has not.</summary>
		private static void WithColumns(Action action) {
			string[] arrayNames=new[] { "Carrier","Phone","Type","User","PatName","PatDOB","DateService","DateSent","DateSentOrig","TrackStat","DateStat","Error","GroupNum","GroupName","SubName","SubDOB","SubID","Amount" };
			try {
				for(int i=0;i<arrayNames.Length;i++) {
					DisplayFields.Insert(new DisplayField { InternalName=arrayNames[i],Description="",ColumnWidth=55,ItemOrder=i,Category=DisplayFieldCategory.OutstandingInsReport });
				}
				DisplayFields.RefreshCache();
				action();
			}
			finally {
				DataCore.NonQ("DELETE FROM displayfield WHERE Category="+POut.Int((int)DisplayFieldCategory.OutstandingInsReport));
				DisplayFields.RefreshCache();
			}
		}

		private static List<Claim> MakeOutstanding(string carrierName) {
			Carrier carrier=CarrierT.CreateCarrier(carrierName);
			DataCore.NonQ("UPDATE carrier SET Phone='555-555-0142' WHERE CarrierNum="+POut.Long(carrier.CarrierNum));
			Carriers.RefreshCache();
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			List<Claim> listClaims=new List<Claim>();
			foreach((string fName,int daysService,string claimType,double fee) in new[] { ("Alex",90,"P",100.05),("Blake",80,"S",1250),("Casey",70,"PreAuth",30.5) }) {
				Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:fName,middleI:"Q",birthDate:new DateTime(1984,3,17));
				InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum,"ID"+fName);
				Claim claim=new Claim { PatNum=patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,ClaimStatus="S",ClaimType=claimType,DateSent=DateTime.Today.AddDays(-60),
					DateSentOrig=DateTime.Today.AddDays(-65),DateService=DateTime.Today.AddDays(-daysService),ClaimFee=fee };
				Claims.Insert(claim);
				listClaims.Add(claim);
			}
			return listClaims;
		}

		///<summary>What the window shows: its rows as they are shown, its total and count; what Export writes; its first printed page.</summary>
		private static (string shown,string file,string page) Read(Form form) {
			GridOD gridOD=WindowRig.Get<GridOD>(form,"gridMain");
			string shown=string.Join("\r\n",gridOD.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))))+"\r\n"+WindowRig.Get<Control>(form,"textBox1").Text+" "
				+WindowRig.Get<Control>(form,"labelClaimCount").Text;
			using StringWriter stringWriter=new StringWriter();
			form.GetType().GetMethod("WriteExport",FLAGS)!.Invoke(form,new object[] { stringWriter });
			WindowRig.Set(form,"headingPrinted",false);
			WindowRig.Set(form,"pagesPrinted",0);
			using Bitmap bitmap=new Bitmap(1100,850);
			Graphics graphics=Graphics.FromImage(bitmap);//the window disposes it
			graphics.Clear(Color.White);
			form.GetType().GetMethod("pd_PrintPage",FLAGS)!.Invoke(form,new object[] { form,
				new PrintPageEventArgs(graphics,new Rectangle(25,50,1050,750),new Rectangle(0,0,1100,850),new PageSettings(new PrinterSettings())) });
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Bmp);
			return (shown,stringWriter.ToString(),Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(memoryStream.ToArray())));
		}

		private static void FillGrid(Form form,List<long>? listPatNumsSaved=null) {
			form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,new object?[] { false,listPatNumsSaved });
		}

		private static (string shown,string file,string page) RunOutstanding(string carrierName,Action<Form>? actionThen=null) {
			(string shown,string file,string page) read=("","","");
			WithColumns(() => WindowRig.Run(() => {
				using Form form=new FormRpOutstandingIns();
				WindowRig.Call(form,"FormRpOutIns_Load");
				WindowRig.Get<Control>(form,"textCarrier").Text=carrierName;
				FillGrid(form);
				actionThen?.Invoke(form);
				read=Read(form);
			}));
			return read;
		}

		[TestMethod]
		public void OutstandingInsuranceClaims_TheListThePageAndTheFile_AreTheSame() {
			string carrierName=Unique("Example Mutual ");
			List<Claim> listClaims=MakeOutstanding(carrierName);
			(string shown,string file,string page) readDb=RunOutstanding(carrierName);
			StringAssert.Contains(readDb.shown,"$1,380.55 3 claims");
			Assert.IsFalse(readDb.shown.Contains("0001"),"A claim without a tracking status has no date of one.");
			StringAssert.Contains(readDb.shown,"3/17/1984");
			AnswersWith(reportRunRequest => MakeClaims(reportRunRequest.Text==null ? new List<Claim>() : listClaims));
			(string shown,string file,string page) readApi=RunOutstanding(carrierName);
			Assert.AreEqual(readDb.shown,readApi.shown);
			Assert.AreEqual(readDb.file,readApi.file);
			Assert.AreEqual(readDb.page,readApi.page);
			ReportRunRequest reportRunRequestAsked=_listAsked.Last().reportRunRequest;
			Assert.AreEqual(carrierName,reportRunRequestAsked.Text);
			Assert.IsNull(reportRunRequestAsked.DateFrom);
			Assert.AreEqual(DateOnly.FromDateTime(DateTime.Today.AddDays(-30)),reportRunRequestAsked.DateTo);
			Assert.IsNull(reportRunRequestAsked.PatNums);
			Assert.AreEqual("{\"DateBy\":\"DateSent\",\"PreAuths\":\"Include\",\"IncludeSuppressed\":false}",reportRunRequestAsked.Options!.Value.GetRawText());
		}

		[TestMethod]
		public void OutstandingInsuranceClaims_BirthDates_AreWhole_AndHiddenWhenTheServiceSaysSo() {
			string carrierName=Unique("Example Mutual ");
			List<Claim> listClaims=MakeOutstanding(carrierName);
			bool isDobMaskedWas=PrefC.GetBool(PrefName.PatientDOBMasked);
			try {
				Prefs.UpdateBool(PrefName.PatientDOBMasked,true);
				(string shown,string file,string page) readDb=RunOutstanding(carrierName);
				StringAssert.Contains(readDb.shown,"3/17/1984");
				StringAssert.Contains(readDb.file,"3/17/1984");
				AnswersWith(reportRunRequest => MakeClaims(listClaims));
				Assert.AreEqual(readDb,RunOutstanding(carrierName));
				AnswersWith(reportRunRequest => MakeClaims(listClaims,isMasked:true));
				(string shown,string file,string page)=RunOutstanding(carrierName,form => {
					WindowRig.Get<GridOD>(form,"gridMain").SetSelected(0,true);
					WindowRig.Call(form,"RefreshSelectedInfo");
					Assert.AreEqual("xx/xx/xxxx",WindowRig.Get<Control>(form,"textPatDOB").Text);
				});
				StringAssert.Contains(shown,"xx/xx/xxxx");
				StringAssert.Contains(file,"xx/xx/xxxx");
				Assert.IsFalse(file.Contains("1984") || file.Contains("0001"),file);
			}
			finally {
				Prefs.UpdateBool(PrefName.PatientDOBMasked,isDobMaskedWas);
			}
		}

		[TestMethod]
		public void OutstandingInsuranceClaims_AfterASave_OnlyItsPatientIsReadAgain_AndTheRowsKeepTheirPlaces() {
			string carrierName=Unique("Example Mutual ");
			List<Claim> listClaims=MakeOutstanding(carrierName);
			AnswersWith(reportRunRequest => MakeClaims(listClaims.Where(x => reportRunRequest.PatNums==null || reportRunRequest.PatNums.Contains(x.PatNum))));
			(string shown,string file,string page) read=RunOutstanding(carrierName,form => {
				listClaims[1].ClaimFee=1300;
				listClaims.RemoveAt(0);//received
				listClaims.Add(new Claim { ClaimNum=987654,PatNum=listClaims[0].PatNum,PlanNum=listClaims[0].PlanNum,InsSubNum=listClaims[0].InsSubNum,ClaimType="P",DateSent=DateTime.Today.AddDays(-60),
					DateSentOrig=DateTime.Today.AddDays(-60),DateService=DateTime.Today.AddDays(-75),ClaimFee=1 });
				long patNumReceived=WindowRig.Get<List<RpOutstandingIns.OutstandingInsClaim>>(form,"_listOutstandingInsClaims")[0].PatNum;
				FillGrid(form,new List<long> { patNumReceived,listClaims[0].PatNum });
				CollectionAssert.AreEqual(new[] { patNumReceived,listClaims[0].PatNum },_listAsked.Last().reportRunRequest.PatNums);
				CollectionAssert.AreEqual(new[] { listClaims[0].ClaimNum,987654,listClaims[1].ClaimNum },WindowRig.Get<GridOD>(form,"gridMain").ListGridRows
					.Select(x => ((RpOutstandingIns.OutstandingInsClaim)x.Tag).ClaimNum).ToArray(),"By date of service, as in the report.");
				WindowRig.Get<Control>(form,"textCarrier").Text=carrierName.Substring(0,carrierName.Length-1);
				FillGrid(form,new List<long> { listClaims[0].PatNum });
				Assert.IsNull(_listAsked.Last().reportRunRequest.PatNums,"A filter was changed since: the rest of the list would not fit it.");
			});
			StringAssert.EndsWith(read.shown,"$1,331.50 3 claims");
		}

		///<summary>With no clinic selected the window shows every clinic. A list with none in it is refused.</summary>
		[TestMethod]
		public void OutstandingInsuranceClaims_NoClinicSelected_AskForEveryClinic() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			ClinicT.CreateClinic(Unique("Main "));
			Clinics.RefreshCache();
			AnswersWith(reportRunRequest => MakeClaims(new List<Claim>()));
			WindowRig.Run(() => {
				using Form form=new FormRpOutstandingIns();
				WindowRig.Call(form,"FormRpOutIns_Load");
				OpenPmsDental.UI.ComboBoxClinicPicker comboClinics=WindowRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(form,"comboClinics");
				comboClinics.IsNothingSelected=true;
				Assert.AreEqual(0,comboClinics.ListClinicNumsSelected.Count,"else this test says nothing");
				FillGrid(form);
			});
			Assert.IsNull(_listAsked.Last().reportRunRequest.ClinicNums);
		}

		[TestMethod]
		public void OutstandingInsuranceClaims_ATrackingStatus_IsSeenWhenTheWindowOpens() {
			AnswersWith(reportRunRequest => {
				JsonObject jsonObject=MakeClaims(new List<Claim>());
				jsonObject["Notes"]!.AsArray().Add("HasTracking");
				return jsonObject;
			});
			WindowRig.Run(() => {
				using Form form=new FormRpOutstandingIns();
				Check(form,"checkIgnoreCustom");
				WindowRig.Call(form,"FormRpOutIns_Load");
				Assert.IsFalse(WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkIgnoreCustom").Checked);
				Check(form,"checkIgnoreCustom");
				FillGrid(form);
				Assert.IsTrue(WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkIgnoreCustom").Checked,"Later it is the user's.");
			});
			CollectionAssert.AreEqual(new[] { false,true },_listAsked.Select(x => x.reportRunRequest.Options!.Value.GetProperty("IncludeSuppressed").GetBoolean()).ToArray());
		}

		///<summary>A blank last day showed no claim at all.</summary>
		[TestMethod]
		public void OutstandingInsuranceClaims_WithoutALastDay_AreThoseUntilToday() {
			string carrierName=Unique("Example Mutual ");
			MakeOutstanding(carrierName);
			(string shown,string file,string page) read=RunOutstanding(carrierName,form => {
				WindowRig.Get<OpenPmsDental.UI.TabControl>(form,"tabControlDate").SelectedTab=WindowRig.Get<OpenPmsDental.UI.TabPage>(form,"tabDateRange");
				WindowRig.Get<ODDateRangePicker>(form,"dateRangePicker").SetDateTimeTo(DateTime.MinValue);
				FillGrid(form);
			});
			StringAssert.EndsWith(read.shown," 3 claims");
		}
		#endregion Outstanding Insurance Claims

		[TestMethod]
		public void AuditTrail_TheProgramWritesNoLine_ForAReportByTheApi() {
			string text=Unique("Report run ");
			long Count() => PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE LogText='"+POut.String(text)+"'"));
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			foreach(string report in ReportRuns.ReportsInThisBuild) {
				ReportRunL.LogOpened("OD"+report,text);
			}
			Assert.AreEqual(0,Count(),"The service writes it with the run.");
			ReportRunL.LogOpened("ODEraAutoProcessed",text);//not one of the form
			Assert.AreEqual(1,Count());
			ApiRouting.FuncIsReadRoutedOverride=null;
			ReportRunL.LogOpened("ODPayments",text);
			Assert.AreEqual(2,Count(),"Switched off: as it was.");
		}
	}
}
