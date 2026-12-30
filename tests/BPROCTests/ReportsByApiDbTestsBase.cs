// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): what the tests of reports read both ways share: made-up rows of every kind of amount in this run's scratch database, the three users (an
// administrator, one who may see their own provider only, and one who is limited to their clinics), and the comparison of what a window prints and exports from the database and through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;
using UnitTestsCore;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiCall=OpenPmsDentalBusiness.Api.ApiCall;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using GridOD=OpenPmsDental.UI.GridOD;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace BPROCTests {
	public abstract class ReportsByApiDbTestsBase {
		protected static readonly DateTime DATE=new DateTime(2004,3,2);
		private bool _isClinicsOnWas;
		protected Userod? _userodWas;
		protected Clinic _clinicMain=new Clinic();
		protected Clinic _clinicHidden=new Clinic();
		protected Clinic _clinicOther=new Clinic();
		protected long _provNumOwn;
		protected long _provNumOther;
		protected Userod _userodOwn=new Userod();
		protected Userod _userodLimited=new Userod();
		protected readonly List<(string report,ReportRunRequest reportRunRequest)> _listAsked=new List<(string,ReportRunRequest)>();
		///<summary>The tables of the page that was printed last from the database: for a report whose window makes its table itself.</summary>
		protected List<DataTable> _listTablesDb=new List<DataTable>();
		protected static List<DataTable> _listTablesPrinted=new List<DataTable>();
		///<summary>The rows that FillRowsShown read from a window's grid.</summary>
		protected List<string[]> _listRowsShown=new List<string[]>();

		protected static string Unique(string text) {
			return text+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_isClinicsOnWas=PrefC.HasClinicsEnabled;
			_userodWas=Security.CurUser;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => throw new AssertFailedException("The API was asked.");
			Prefs.UpdateBool(PrefName.EasyNoClinics,false);
			ClearRows();
			MakeRows();
		}

		[TestCleanup]
		public void TestCleanup() {
			ReportRuns.FuncAnswerOverride=null;
			ReportLists.FuncAnswerOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			if(ProcDb.SkipReason==null) {
				Security.CurUser=_userodWas;
				Prefs.UpdateBool(PrefName.EasyNoClinics,!_isClinicsOnWas);
				ClearRows();
			}
		}

		///<summary>The reports count everybody: the patients of the tests before, and what was done for them, are removed from the scratch database.</summary>
		internal static void ClearRows() {
			foreach(string table in new[] { "patient","procedurelog","procnote","procmultivisit","claim","claimproc","claimpayment","claimsnapshot","adjustment","payment","paysplit","payplan","payplancharge","payplanlink",
				"appointment","schedule","scheduleop","treatplan","proctp","treatplanattach","insplan","inssub","patplan","benefit","discountplan","discountplansub","refattach","rxpat","journalentry","transaction",
				"supplyledger","clinic","userclinic","providerclinic" })//with a table for each clinic a report would get longer with every test
			{
				DataCore.NonQ("DELETE FROM `"+table+"`");
			}
			Clinics.RefreshCache();
			UserClinics.RefreshCache();
		}

		///<summary>Every kind of amount, for two providers and for none, in three clinics and in none, on several days.</summary>
		protected void MakeRows() {
			_clinicMain=ClinicT.CreateClinic(Unique("Main "));
			_clinicHidden=ClinicT.CreateClinic(Unique("Old "),isHidden:true);
			_clinicOther=ClinicT.CreateClinic(Unique("West "));
			_provNumOwn=ProviderT.CreateProvider(Unique("p"),fName:"Pat",lName:Unique("Example"));
			_provNumOther=ProviderT.CreateProvider(Unique("q"),fName:"Quinn",lName:Unique("Example"));
			DataCore.NonQ("UPDATE provider SET HourlyProdGoalAmt=150 WHERE ProvNum IN ("+_provNumOwn+","+_provNumOther+")");
			Providers.RefreshCache();
			Clinics.RefreshCache();
			long userGroupNum=UserGroupT.CreateUserGroup(Unique("Reports "));
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ReportProdIncAllProviders });
			GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ReportDailyAllProviders });
			long userGroupNumOwn=UserGroupT.CreateUserGroup(Unique("Reports "));
			GroupPermissions.RefreshCache();
			_userodOwn=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNumOwn });
			_userodOwn.ProvNum=_provNumOwn;
			_userodLimited=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum },isClinicIsRestricted:true);
			UserClinics.Insert(new UserClinic(_clinicMain.ClinicNum,_userodLimited.UserNum));
			UserClinics.Insert(new UserClinic(_clinicHidden.ClinicNum,_userodLimited.UserNum));
			UserClinics.RefreshCache();
			string lName=Unique("Sampleton");
			Patient patientA=PatientT.CreatePatient(lName:lName,fName:"Alex",middleI:"Q");
			Patient patientB=PatientT.CreatePatient(lName:lName,fName:"Blake");
			DataCore.NonQ("UPDATE patient SET MiddleI=NULL WHERE PatNum="+POut.Long(patientB.PatNum));//as in old rows
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Example Mutual ")).CarrierNum);
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Discount ")).DefNum;
			long payType=DefT.CreateDefinition(DefCat.PaymentTypes,Unique("Check ")).DefNum;
			long unearnedType=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Prepayment ")).DefNum;
			long payTypeIns=DefT.CreateDefinition(DefCat.InsurancePaymentType,Unique("EFT ")).DefNum;
			int day=0;
			foreach((long provNum,long clinicNum,double fee) in new[] { (_provNumOwn,_clinicMain.ClinicNum,1250.10),(_provNumOther,_clinicMain.ClinicNum,99.95),(_provNumOwn,_clinicHidden.ClinicNum,310.0),
				(_provNumOther,0,80.4),(_provNumOwn,_clinicOther.ClinicNum,1000.0) })
			{
				Patient patient=day%2==0 ? patientA : patientB;
				DateTime date=DATE.AddDays(day);
				day++;
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.C,"",fee,date,provNum:provNum);
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(clinicNum)+",ProvNum="+POut.Long(provNum)+",DateComplete="+POut.Date(date)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				ClaimPayment claimPayment=ClaimPaymentT.CreateClaimPayment(date.AddDays(10),fee/2,"EFT-7","","","",date.AddDays(10),payTypeIns,0,0);
				ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procedure.ProcNum,insPlan.PlanNum,0,date,cps:ClaimProcStatus.Received,insPayAmt:fee/2);
				DataCore.NonQ("UPDATE claimproc SET InsPayAmt="+POut.Double(fee/2)+",WriteOff="+POut.Double(fee/10)+",DateCP="+POut.Date(date.AddDays(10))+",DateSuppReceived="+POut.Date(date.AddDays(9))+",ProvNum="
					+POut.Long(provNum)+",ClinicNum="+POut.Long(clinicNum)+(provNum==_provNumOther ? "" : ",ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum))+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
				long claimSnapshotNum=ClaimSnapshots.Insert(new ClaimSnapshot { ProcNum=procedure.ProcNum,ClaimType="P",Writeoff=fee/8,InsPayEst=fee/2,Fee=fee,ClaimProcNum=claimProc.ClaimProcNum });
				DataCore.NonQ("UPDATE claimsnapshot SET DateTEntry="+POut.DateT(date.AddDays(1).AddHours(9))+" WHERE ClaimSnapshotNum="+POut.Long(claimSnapshotNum));
				Adjustment adjustment=new Adjustment { PatNum=patient.PatNum,AdjType=adjType,AdjAmt=-fee/20,AdjDate=date,ProcDate=date,ProvNum=provNum,ClinicNum=clinicNum };
				Adjustments.Insert(adjustment);
				DataCore.NonQ("UPDATE adjustment SET DateEntry="+POut.Date(date)+" WHERE AdjNum="+POut.Long(adjustment.AdjNum));
				Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,fee/4,date.AddDays(3),payType:payType);
				PaySplitT.CreateSplit(clinicNum,patient.PatNum,payment.PayNum,0,date,procedure.ProcNum,provNum,fee/8,0,datePay:date.AddDays(3));
				PaySplitT.CreateSplit(clinicNum,patient.PatNum,payment.PayNum,0,date,0,day==1 ? 0 : provNum,fee/8,unearnedType,datePay:date.AddDays(3));
				DataCore.NonQ("UPDATE paysplit SET DateEntry="+POut.Date(date.AddDays(3))+" WHERE PayNum="+POut.Long(payment.PayNum));
				Operatory operatory=OperatoryT.CreateOperatory(Unique("op"),Unique("op"),provNum,0,clinicNum);
				ScheduleT.CreateSchedule(date,TimeSpan.FromHours(8),TimeSpan.FromHours(12.5),ScheduleType.Provider,provNum:provNum,listOpNums:new List<long> { operatory.OperatoryNum });
				Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,date.AddDays(15).AddHours(9),operatory.OperatoryNum,provNum,clinicNum:clinicNum);
				Procedure procedurePlanned=ProcedureT.CreateProcedure(patient,"D2391",ProcStat.TP,"",fee/3,date,provNum:provNum,aptNum:appointment.AptNum);
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(clinicNum)+",ProvNum="+POut.Long(provNum)+" WHERE ProcNum="+POut.Long(procedurePlanned.ProcNum));
			}
			//A write-off for a whole claim belongs to no procedure: with write-offs by one date it has no description.
			ClaimProc claimProcTotal=ClaimProcT.CreateClaimProc(patientA.PatNum,0,insPlan.PlanNum,0,DATE,cps:ClaimProcStatus.Received);
			DataCore.NonQ("UPDATE claimproc SET InsPayAmt=0,WriteOff=17.35,DateCP="+POut.Date(DATE.AddDays(2))+",DateSuppReceived="+POut.Date(DATE.AddDays(2))+",ProvNum="+POut.Long(_provNumOwn)+",ClinicNum="
				+POut.Long(_clinicMain.ClinicNum)+" WHERE ClaimProcNum="+POut.Long(claimProcTotal.ClaimProcNum));
			Operatories.RefreshCache();
		}

		#region Both ways
		///<summary>What the page that opens prints and exports, and its title bar; what the message boxes said, when no page opens.</summary>
		protected static (string file,string pages,string title) RunWindow(Action action) {
			(string file,string pages,string title) printed=("","","");
			List<string> listTexts=WindowRig.Run(action,formOpen => {
				if(formOpen is FormReportComplex) {
					ReportComplex reportComplex=WindowRig.Get<ReportComplex>(formOpen,"_myReport");
					_listTablesPrinted=reportComplex.ReportObjects.OfType<QueryObject>().Select(x => x.ReportTable.Copy()).ToList();
					(string file,string pages)=ReportPages.PrintSubmitted(reportComplex);
					printed=(file,pages,formOpen.Text);
				}
				return false;
			});
			return printed.pages=="" ? ("","",string.Join(" | ",listTexts)) : printed;
		}

		///<summary>The same window with the same choices, from the database and through the API, as each of the three users: the pages and the files are the same. Gives the questions and the files, in the order of the
		///users.</summary>
		protected List<(ReportRunRequest reportRunRequest,string file)> CompareAsEachUser(string report,Func<Form> funcNew,Action<Form> actionChoose,string load="FormProduction_Load") {
			List<(ReportRunRequest,string)> listAnswers=new List<(ReportRunRequest,string)>();
			foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
				Security.CurUser=userod;
				void Open() {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					if(userod!=_userodOwn) {
						Check(form,"checkAllProv");
					}
					else {
						WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv").SetAll(true);//all that they have there: themselves
					}
					if(PrefC.HasClinicsEnabled) {
						Check(form,"checkAllClin");
					}
					actionChoose(form);
					WindowRig.Call(form,"butOK_Click");
				}
				listAnswers.Add(Compare(report,Open));
			}
			return listAnswers;
		}

		protected (ReportRunRequest reportRunRequest,string file) Compare(string report,Action actionOpen) {
			ApiRouting.FuncIsReadRoutedOverride=null;
			(string file,string pages,string title) printedDb=RunWindow(actionOpen);
			Assert.AreNotEqual("",printedDb.pages,printedDb.title);
			_listTablesDb=_listTablesPrinted;
			_listAsked.Clear();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(reportAsked,reportRunRequest) => {
				_listAsked.Add((reportAsked,reportRunRequest));
				return ReportStandIn.ToRun(StandIn(reportAsked,reportRunRequest));
			};
			(string file,string pages,string title) printedApi=RunWindow(actionOpen);
			Assert.AreEqual(printedDb.file,printedApi.file);
			Assert.AreEqual(printedDb.pages,printedApi.pages);
			Assert.IsFalse(printedDb.title.Contains("as of"),printedDb.title);
			StringAssert.Contains(printedApi.title,"as of 12/28/2026");
			Assert.AreEqual(report,_listAsked.Single().report,"One question for a report.");
			return (_listAsked[0].reportRunRequest,printedApi.file);
		}

		protected static void Check(Form form,string box,bool isChecked=true) {
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,box).Checked=isChecked;
		}

		protected static string GetOptions(ReportRunRequest reportRunRequest) {
			return reportRunRequest.Options?.GetRawText()??"";
		}

		protected static void SetText(Form form,string field,string text) {
			WindowRig.Get<Control>(form,field).Text=text;
		}

		protected static void SetDay(Form form,string field,DateTime date) {
			object calendar=WindowRig.Get<object>(form,field);
			calendar.GetType().GetProperty("SelectionStart")!.SetValue(calendar,date);
		}

		protected static void SetRadio(Form form,string field) {
			WindowRig.Get<RadioButton>(form,field).Checked=true;
		}

		///<summary>Prints the same both ways for each of the three users. Gives the questions and the files in their order. load: "" for a window that has none.</summary>
		protected List<(ReportRunRequest reportRunRequest,string file)> CompareForEach(string report,Func<Form> funcNew,string load,Action<Form> actionChoose,string button="butOK_Click") {
			List<(ReportRunRequest,string)> listAnswers=new List<(ReportRunRequest,string)>();
			foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
				Security.CurUser=userod;
				listAnswers.Add(Compare(report,() => {
					using Form form=funcNew();
					if(load!="") {
						WindowRig.Call(form,load);
					}
					actionChoose(form);
					WindowRig.Call(form,button);
				}));
			}
			Security.CurUser=_userodWas;
			return listAnswers;
		}

		///<summary>The list has the patients of the user's clinics: the administrator sees the one of the clinic West, the limited user does not.</summary>
		protected static void AssertLimited(List<(ReportRunRequest reportRunRequest,string file)> listAnswers,string nameOfOtherClinic="Person3") {
			StringAssert.Contains(listAnswers[0].file,nameOfOtherClinic);
			StringAssert.Contains(listAnswers[2].file,"Person1");
			Assert.IsFalse(listAnswers[2].file.Contains(nameOfOtherClinic),listAnswers[2].file);
			Assert.IsNull(listAnswers[2].reportRunRequest.ClinicNums,"All that the user may see: the service knows which.");
		}

		///<summary>What a window with a grid shows, both ways for each user. Gives the texts of the grid in the order of the users.</summary>
		protected List<string> CompareGrids(Func<Form> funcNew,string load,Action<Form> actionChoose,Func<Form,string>? funcMore=null,bool isOnlyFirstUser=false) {
			List<string> listShown=new List<string>();
			foreach(Userod userod in isOnlyFirstUser ? new[] { _userodWas! } : new[] { _userodWas!,_userodOwn,_userodLimited }) {
				Security.CurUser=userod;
				string Show() {
					string shown="";
					WindowRig.Run(() => {
						using Form form=funcNew();
						WindowRig.Call(form,load);
						actionChoose(form);
						GridOD gridOD=WindowRig.Get<GridOD>(form,"gridMain");
						shown=string.Join("|",gridOD.Columns.Select(x => x.Heading))+"\r\n"+string.Join("\r\n",gridOD.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))))+"\r\n"
							+funcMore?.Invoke(form);
					});
					return shown;
				}
				ApiRouting.FuncIsReadRoutedOverride=null;
				string shownDb=Show();
				RouteByApi();
				Assert.AreEqual(shownDb,Show());
				listShown.Add(shownDb);
			}
			ApiRouting.FuncIsReadRoutedOverride=null;
			Security.CurUser=_userodWas;
			return listShown;
		}

		///<summary>The page that a window with a grid prints is the same both ways, but for the time in its title bar.</summary>
		protected void AssertPrints(Func<Form> funcNew,string load,Action<Form> actionChoose,string button) {
			void Print() {
				using Form form=funcNew();
				WindowRig.Call(form,load);
				actionChoose(form);
				WindowRig.Call(form,button);
			}
			ApiRouting.FuncIsReadRoutedOverride=null;
			(string file,string pages,string title) printedDb=RunWindow(Print);
			Assert.AreNotEqual("",printedDb.pages,printedDb.title);
			RouteByApi();
			(string file,string pages,string title) printedApi=RunWindow(Print);
			ApiRouting.FuncIsReadRoutedOverride=null;
			Assert.AreEqual(printedDb.file,printedApi.file);
			Assert.AreEqual(printedDb.pages,printedApi.pages);
			StringAssert.Contains(printedApi.title,"as of 12/28/2026");
		}

		///<summary>Reads a window's grid from the database into _listRowsShown.</summary>
		protected void FillRowsShown(Func<Form> funcNew,string load,Action<Form> actionChoose) {
			WindowRig.Run(() => {
				using Form form=funcNew();
				WindowRig.Call(form,load);
				actionChoose(form);
				WindowRig.Call(form,"FillGrid");
				_listRowsShown=WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Select(x => x.Cells.Select(y => y.Text).ToArray()).ToList();
			});
		}

		///<summary>From now on the reports and lists are read through the API, whose answers are StandIn's and StandInCall's.</summary>
		protected void RouteByApi() {
			_listAsked.Clear();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => {
				_listAsked.Add((report,reportRunRequest));
				return ReportStandIn.ToRun(StandIn(report,reportRunRequest));
			};
			ReportLists.FuncAnswerOverride=StandInCall;
		}
		#endregion Both ways

		protected static T GetOption<T>(ReportRunRequest reportRunRequest,string name,T defaultValue) {
			return reportRunRequest.Options is JsonElement jsonElement && jsonElement.TryGetProperty(name,out JsonElement value) ? value.Deserialize<T>()! : defaultValue;
		}

		protected static decimal Money(DataRow row,string column) {
			return PIn.Decimal(row[column].ToString());
		}

		///<summary>The three users see what is theirs: the clinic of nobody's list, West, is not in the limited user's file, nor the other provider's in that of the provider.</summary>
		protected void AssertEachSeesTheirs(List<(ReportRunRequest reportRunRequest,string file)> listAnswers) {
			Assert.IsNull(listAnswers[0].reportRunRequest.ProvNums,"All");
			Assert.IsNull(listAnswers[0].reportRunRequest.ClinicNums,"All");
			CollectionAssert.AreEqual(new[] { _provNumOwn },listAnswers[1].reportRunRequest.ProvNums);
			Assert.IsNull(listAnswers[2].reportRunRequest.ClinicNums,"All that the user may see: the service knows which.");
			Assert.AreEqual(3,listAnswers.Select(x => x.file).Distinct().Count());
		}

		///<summary>The service's answer to a question, made from the program's own query for what is asked and what the user may see.</summary>
		protected abstract JsonObject StandIn(string report,ReportRunRequest reportRunRequest);

		///<summary>The answer of an operation that is no report.</summary>
		protected virtual object StandInCall(ApiCall apiCall) {
			throw new AssertFailedException(apiCall.Operation.OperationId);
		}
	}
}
