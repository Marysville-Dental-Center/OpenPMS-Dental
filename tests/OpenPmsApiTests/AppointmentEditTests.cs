// READS-APPT (docs/port-notes/READS-APPT.md, part 5): Edit Appointment, read once from a scratch database and once from the stand-in of the API: the same window; what it asks; what it shows before the answer and
// without one; a save's answer beside what is typed; and the faults that were fixed with it. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Crud=OpenPmsDentalBusiness.Crud;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace OpenPmsApi.Tests {
	///<summary>The window's answer, made of the rows that the test holds.</summary>
	internal sealed class EditPractice:ScreenPractice {
		private const string PATH="/api/v1/appointments/";
		///<summary>AptNum (0 for a new one) and the filters.</summary>
		public Func<long,Dictionary<string,string>,JsonObject?> FuncMake=(aptNum,dictQuery) => null;

		public EditPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(PATH) && (path.EndsWith("/Edit") || path==PATH+"NewEdit");
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			long aptNum=path=="" ? long.Parse(dictQuery.GetValueOrDefault("AptNum","0")) : path==PATH+"NewEdit" ? 0 : long.Parse(path.Substring(PATH.Length).Split('/')[0]);
			return FuncMake(aptNum,dictQuery);
		}
	}

	[TestClass]
	public partial class AppointmentEditTests {
		private const string CODE="T0121";
		private const string FIELD="Sample shade";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string _dbName=ScratchDb.NewName();
		private static readonly DateTime _dateTimeAppt=DateTime.Today.AddDays(20).AddHours(9);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		private static long _provNumOther;
		private static long _operatoryNum;
		private static Patient _patient=null!;
		private static Appointment _appointment=null!;
		private static Appointment _appointmentOther=null!;
		private static InsPlan _insPlan=null!;
		private static Laboratory _laboratory=null!;
		private static LabCase _labCase=null!;
		private static readonly Dictionary<string,Procedure> _dictProcs=new Dictionary<string,Procedure>();
		private static readonly Dictionary<string,Commlog> _dictCommlogs=new Dictionary<string,Commlog>();
		private static EmailMessage _emailMessage=null!;
		private static List<ApptField> _listApptFields=new List<ApptField>();

		#region The practice
		private static Procedure AddProc(string name,double fee,Action<Procedure> action) {
			Procedure procedure=new Procedure { PatNum=_patient.PatNum,ProcStatus=ProcStat.TP,CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcDate=DateTime.Today,DateTP=DateTime.Today,ProvNum=_provNum,ProcFee=fee,
				DiscountPlanAmt=-1 };
			action(procedure);
			long procNum=Crud.ProcedureCrud.Insert(procedure);
			return _dictProcs[name]=Crud.ProcedureCrud.SelectOne(procNum);
		}

		private static Appointment AddAppt(DateTime dateTime,Action<Appointment> action) {
			Appointment appointment=new Appointment { PatNum=_patient.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=dateTime,ProvNum=_provNum,Pattern="//XXXXXX//",PatternSecondary="",ProcDescript="Sample",ProcsColored="",
				Note="",ProvBarText="",Confirmed=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true)[0].DefNum };
			action(appointment);
			return Crud.AppointmentCrud.SelectOne(Crud.AppointmentCrud.Insert(appointment));
		}

		private static void AddCommlog(string note,DateTime dateTime) {
			Commlog commlog=new Commlog { PatNum=_patient.PatNum,CommDateTime=dateTime,Note=note,CommType=Defs.GetDefsForCategory(DefCat.CommLogTypes,true)[0].DefNum };
			commlog.CommlogNum=Crud.CommlogCrud.Insert(commlog);
			_dictCommlogs[note]=commlog;
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsApptEdit").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
			Prefs.UpdateBoolNoCache(PrefName.EasyHideDentalSchools,true);
			Cache.Refresh(InvalidType.AllLocal);
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocE",LName="Sample",FName="Dana" });
			_provNumOther=Crud.ProviderCrud.Insert(new Provider { Abbr="DocF",LName="Sample",FName="Farid" });
			_operatoryNum=Crud.OperatoryCrud.Insert(new Operatory { OpName="Sample 1",Abbrev="S1",ProvDentist=_provNum });
			Crud.ProcedureCodeCrud.Insert(new ProcedureCode { ProcCode=CODE,Descript="Sample exam",AbbrDesc="Exam",ProcCat=Defs.GetDefsForCategory(DefCat.ProcCodeCats,true)[0].DefNum });
			Crud.ApptFieldDefCrud.Insert(new ApptFieldDef { FieldName=FIELD,PickList="" });
			_laboratory=new Laboratory { Description="Sample Lab",Phone="555-0150" };
			_laboratory.LaboratoryNum=Crud.LaboratoryCrud.Insert(_laboratory);
			Cache.Refresh(InvalidType.AllLocal);
			_patient=new Patient { LName="Sampleton",FName="Dora",PatStatus=PatientStatus.Patient,PriProv=_provNum,Birthdate=new DateTime(1985,6,7),HmPhone="555-0111",WkPhone="555-0112",WirelessPhone="555-0113",
				Email="dora@example.com",AddrNote="Ring twice",CreditType="A",BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum,EstBalance=12.5,BalTotal=40.25 };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			_patient=Patients.GetPat(_patient.PatNum);
			Carrier carrier=new Carrier { CarrierName="Sample Carrier" };
			carrier.CarrierNum=Crud.CarrierCrud.Insert(carrier);
			_insPlan=new InsPlan { CarrierNum=carrier.CarrierNum,PlanType="" };
			_insPlan.PlanNum=Crud.InsPlanCrud.Insert(_insPlan);
			long insSubNum=Crud.InsSubCrud.Insert(new InsSub { PlanNum=_insPlan.PlanNum,Subscriber=_patient.PatNum,SubscriberID="S1" });
			Crud.PatPlanCrud.Insert(new PatPlan { PatNum=_patient.PatNum,InsSubNum=insSubNum,Ordinal=1 });
			Cache.Refresh(InvalidType.AllLocal);
			_appointment=AddAppt(_dateTimeAppt,x => { x.Note="Call before";x.DateTimeAskedToArrive=_dateTimeAppt.AddMinutes(-10); });
			_appointmentOther=AddAppt(_dateTimeAppt.AddDays(7),x => x.ProcDescript="Other");
			AddProc("Attached",100,x => { x.AptNum=_appointment.AptNum;x.Discount=20; });
			AddProc("Free",50,x => x.ToothNum="3");
			AddProc("Elsewhere",70,x => x.AptNum=_appointmentOther.AptNum);
			Crud.ClaimProcCrud.Insert(new ClaimProc { ProcNum=_dictProcs["Attached"].ProcNum,PatNum=_patient.PatNum,PlanNum=_insPlan.PlanNum,InsSubNum=insSubNum,ProvNum=_provNum,Status=ClaimProcStatus.Estimate,InsEstTotal=30,InsPayEst=30,
				InsEstTotalOverride=-1,WriteOffEst=-1,WriteOffEstOverride=-1,ProcDate=DateTime.Today,DateCP=DateTime.Today });
			DateTime date=DateTime.Today.AddDays(-4);
			AddCommlog("In the afternoon",date.AddHours(14));//entered first
			AddCommlog("In the morning",date.AddHours(9));
			AddCommlog("Long ago",date.AddDays(-300));
			_emailMessage=new EmailMessage { PatNum=_patient.PatNum,AptNum=_appointment.AptNum,MsgDateTime=date.AddHours(11),Subject="At eleven",BodyText="" };
			_emailMessage.EmailMessageNum=Crud.EmailMessageCrud.Insert(_emailMessage);
			foreach(string value in new[] { "A2","B1" }) {//two computers wrote it
				ApptField apptField=new ApptField { AptNum=_appointment.AptNum,FieldName=FIELD,FieldValue=value };
				apptField.ApptFieldNum=Crud.ApptFieldCrud.Insert(apptField);
				_listApptFields.Add(apptField);
			}
			_labCase=new LabCase { PatNum=_patient.PatNum,LaboratoryNum=_laboratory.LaboratoryNum,ProvNum=_provNum,AptNum=_appointment.AptNum,Instructions="Shade A2",InvoiceNum="",DateTimeSent=DateTime.Today.AddHours(8) };
			_labCase.LabCaseNum=Crud.LabCaseCrud.Insert(_labCase);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		#region The answer
		private static JsonObject MakeProcedure(Procedure procedure,decimal portion) {
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),procedure);
			jsonObject["ETag"]="\"p"+procedure.ProcNum+"\"";
			jsonObject["IsNoteSigned"]=false;
			jsonObject["Note"]="";
			jsonObject["NoteUserNum"]=null;
			jsonObject["PatientPortion"]=portion;
			return jsonObject;
		}

		private static JsonObject MakeComm(string note) {
			return ScreenPractice.ToNode(new AppointmentEditComm { CommlogNum=_dictCommlogs[note].CommlogNum,CommType=_dictCommlogs[note].CommType,CommSource=_dictCommlogs[note].CommSource.ToString(),
				DateTime=new DateTimeOffset(_dictCommlogs[note].CommDateTime),Text=note });
		}

		///<summary>By number, as the API lists them: neither in the grid's order nor by time.</summary>
		private static JsonObject MakeWindow(Appointment? appointment) {
			JsonObject jsonObject=new JsonObject();
			if(appointment!=null) {
				JsonObject jsonObjectAppointment=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointment);
				jsonObjectAppointment["ETag"]="\"a"+appointment.AptNum+"\"";
				jsonObjectAppointment["IsRecallAppointment"]=null;//the preference UnscheduledListNoRecalls is off
				jsonObject["Appointment"]=jsonObjectAppointment;
				jsonObject["LabCases"]=ScreenPractice.ToArray(new[] { ScreenPractice.ToNode(new AppointmentEditWindowLabCasesItem { LabCaseNum=_labCase.LabCaseNum,LaboratoryNum=_labCase.LaboratoryNum,
					Laboratory=_labCase.LaboratoryNum==_laboratory.LaboratoryNum ? _laboratory.Description : "",Instructions=_labCase.Instructions,ProvNum=_labCase.ProvNum,DateTimeSent=new DateTimeOffset(_labCase.DateTimeSent) }) });
			}
			jsonObject["Procedures"]=ScreenPractice.ToArray(new[] { MakeProcedure(_dictProcs["Attached"],50),MakeProcedure(_dictProcs["Free"],50),MakeProcedure(_dictProcs["Elsewhere"],70) });
			jsonObject["OtherAppointments"]=ScreenPractice.ToArray(new[] { appointment==null ? _appointment : null,_appointmentOther }.Where(x => x!=null).Select(x => ScreenPractice.ToNode(
				new AppointmentEditWindowOtherAppointmentsItem { AptNum=x!.AptNum,AptDateTime=new DateTimeOffset(x.AptDateTime),AptStatus=x.AptStatus.ToString(),ProcDescript=x.ProcDescript,ProcedureCount=1 })));
			jsonObject["ApptFields"]=ScreenPractice.ToArray(new[] { ScreenPractice.ToNode(new AppointmentEditWindowApptFieldsItem { FieldName=FIELD,ApptFieldNum=appointment==null ? (long?)null : _listApptFields[0].ApptFieldNum,
				FieldValue=appointment==null ? "" : _listApptFields[0].FieldValue }) });
			List<JsonObject> listComms=new List<JsonObject> { MakeComm("Long ago"),MakeComm("In the morning"),MakeComm("In the afternoon") };
			if(appointment!=null) {
				listComms.Insert(2,ScreenPractice.ToNode(new AppointmentEditComm { EmailMessageNum=_emailMessage.EmailMessageNum,DateTime=new DateTimeOffset(_emailMessage.MsgDateTime),Text=_emailMessage.Subject }));
			}
			jsonObject["Comms"]=ScreenPractice.ToArray(listComms);
			jsonObject["HasMoreComms"]=false;
			jsonObject["Balances"]=new JsonObject { ["EstBalance"]=12.5m,["FamilyBalance"]=40.25m };
			jsonObject["PatientPortion"]=appointment==null ? 0m : 50m;
			jsonObject["IsHL7MessageSent"]=false;
			jsonObject["PatInsPlan1"]=new JsonObject { ["PlanNum"]=_insPlan.PlanNum,["CarrierName"]="Sample Carrier" };
			jsonObject["PatInsPlan2"]=null;
			jsonObject["HasInvalidPatPlans"]=false;
			jsonObject["InvalidPatPlans"]=new JsonArray();
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(new List<long> { _patient.PatNum }) };
			jsonObject["Patient"]=ScreenPractice.ToNode(new AppointmentEditPatient { PatNum=_patient.PatNum,Guarantor=_patient.Guarantor,LName=_patient.LName,FName=_patient.FName,MiddleI=_patient.MiddleI,
				Preferred=_patient.Preferred,Birthdate=DateOnly.FromDateTime(_patient.Birthdate),AgeYears=Patients.DateToAge(_patient.Birthdate),HmPhone=_patient.HmPhone,WkPhone=_patient.WkPhone,WirelessPhone=_patient.WirelessPhone,
				TxtMsgOk=_patient.TxtMsgOk.ToString(),Email=_patient.Email,CreditType=_patient.CreditType,BillingType=_patient.BillingType,AddrNote=_patient.AddrNote,PriProv=_patient.PriProv,
				PatStatus=_patient.PatStatus.ToString(),Position=_patient.Position.ToString(),Gender=_patient.Gender.ToString() });
			return jsonObject;
		}
		#endregion The answer

		#region The rig
		///<summary>The program with one of the two ways to read.</summary>
		private sealed class Rig:IDisposable {
			public readonly AppointmentsApiKit? Kit;
			public readonly EditPractice Practice=null!;
			private readonly ApiEventStream? _apiEventStream;

			public Rig(bool isApi) {
				ScratchDb.Connect(_dbName);
				if(isApi) {
					Kit=new AppointmentsApiKit();
					Kit.Api.Documents["/schedules/Day"]=new JsonObject { ["Items"]=new JsonArray() };//nobody's hours are entered
					Practice=new EditPractice(Kit.Server) { FuncMake=(aptNum,dictQuery) => aptNum==0 ? MakeWindow(null) : aptNum==_appointment.AptNum ? MakeWindow(_appointment) : null };
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Appointments;
				}
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
			}

			public void Happens(string type,long key) {
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Change(),Type=type,PatNum=_patient.PatNum,Key=key };
				if(_apiEventStream!.History.Add(apiEvent,out _)) {
					WindowRig.Get<List<IApiEventFollower>>(_apiEventStream,"_listFollowers").ToList().ForEach(x => x.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1")));
				}
			}

			///<summary>Method, operation's path and filters of what was sent, and forgets them.</summary>
			public string TakeAsked() {
				string asked=string.Join("\n",Kit!.Server.GetRequests().Select(x => (x.Method=="GET" ? "" : x.Method+" ")+Uri.UnescapeDataString(x.PathAndQuery).Substring("/api/v1".Length)));
				Kit.Server.ClearRequests();
				return asked;
			}

			public void Dispose() {
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				Kit?.Dispose();
			}
		}

		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static void Pump(int ms=300) {
			DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
			while(DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		private static string PathOfWindow => "/appointments/"+_appointment.AptNum+"/Edit?Parts=Comms,LabCases,Balances,EstPatientPortion";

		private static FormApptEdit MakeNew() {
			return new FormApptEdit(0,_patient.PatNum,true,_patient,dateTNew:_dateTimeAppt.AddDays(1),opNumNew:_operatoryNum) { IsNew=true };
		}

		///<summary>Opens the window without showing it. isFilledAwaited: until the answer is in it. Returns the message boxes that came.</summary>
		private static List<string> InWindow(Func<FormApptEdit> funcMake,Action<FormApptEdit> action,bool isFilledAwaited=true) {
			return WindowRig.Run(() => {
				using FormApptEdit form=funcMake();
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				WindowRig.Call(form,"FormApptEdit_Load");
				if(isFilledAwaited && ApiRouting.IsReadInThisBuild(ApiArea.Appointments)) {
					WaitUntil(() => IsFilled(form),"the window");
				}
				action(form);
			});
		}

		private static bool IsFilled(FormApptEdit form) {
			return WindowRig.Get<bool>(form,"_isFilled");
		}

		private static List<string> GetRows(FormApptEdit form,string name) {
			return WindowRig.Get<GridOD>(form,name).ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))).ToList();
		}

		private static string GetPortion(FormApptEdit form) {
			return GetRows(form,"gridPatient").Single(x => x.StartsWith("Est. Patient Portion|")).Split('|')[1];
		}

		///<summary>Every control's text, whether it can be used and is wanted, and the rows and the selection of every grid.</summary>
		private static List<string> Describe(FormApptEdit form) {
			List<string> listLines=new List<string> { "title="+form.Text };
			void Add(Control control) {
				if(control is ScreenNoticePanel) {
					return;
				}
				if(control.Name!="") {
					listLines.Add(control.Name+"="+control.Text+(control.Enabled ? "" : " (disabled)"));
				}
				if(control is GridOD grid) {
					listLines.AddRange(grid.ListGridRows.Select((x,i) => control.Name+"["+i+"]"+(grid.SelectedIndices.Contains(i) ? "*" : "")+"="+string.Join("|",x.Cells.Select(y => y.Text))));
				}
				if(control is OpenPmsDental.UI.ComboBox comboBox) {
					listLines.Add(control.Name+".SelectedIndex="+comboBox.SelectedIndex);
				}
				foreach(Control controlChild in control.Controls) {
					Add(controlChild);
				}
			}
			foreach(Control control in form.Controls) {
				Add(control);
			}
			listLines.Add("pattern="+WindowRig.Get<Appointment>(form,"_appointment").Pattern);
			return listLines;
		}

		private static void Close(FormApptEdit form) {
			WindowRig.CallWith(form,"FormApptEdit_FormClosing",new FormClosingEventArgs(CloseReason.UserClosing,false));
		}
		#endregion The rig

		#region Finish and Send
		///<summary>What eClinicalWorks' button does once the appointment is saved. funcAnswer: what the API says to the charge; null: this program knows no API that exchanges messages.</summary>
		private static (bool isClosing,List<string> messages) Finish(Func<FakeRawAnswer>? funcAnswer,string method="SendFinished",List<Procedure>? listProcedures=null) {
			string[] arrayConnectionFields={ "_serverName","_serverNameT","_connectionString","_connectionStringT" };
			bool isClosing=false;
			PdfSharpSetup.Init();//as every program does at start
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				WindowRig.Set(form,"_patient",_patient);
				if(funcAnswer!=null) {
					OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride=_ => true;
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit!.Server.FuncRaw;
					rig.Kit.Server.FuncRaw=x => x.PathAndQuery.EndsWith("/hl7msgs/Charges",StringComparison.Ordinal) ? funcAnswer() : funcRaw?.Invoke(x);
					try {
						if(method=="SendFinished") {
							WindowRig.CallThis(form,method,listProcedures??new List<Procedure>());
						}
						else {
							WindowRig.Call(form,method);
						}
					}
					finally {
						OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride=null;
					}
				}
				else {
					List<FieldInfo> listFields=arrayConnectionFields.Select(x => typeof(DataConnection).GetField(x,BindingFlags.NonPublic|BindingFlags.Static)!).ToList();
					List<object?> listBefore=listFields.ConvertAll(x => x.GetValue(null));
					HL7Defs.GetFirstOrDefault(x => x.IsEnabled);//in memory
					listFields.ForEach(x => x.SetValue(null,""));//as the program is at a practice: without the database
					try {
						WindowRig.CallThis(form,"SendFinished",new List<Procedure>());
					}
					finally {
						for(int i=0;i<listFields.Count;i++) {
							listFields[i].SetValue(null,listBefore[i]);
						}
					}
				}
				isClosing=form.IsEcwCloseOD;
			});
			return (isClosing,listMessages);
		}

		private static FakeRawAnswer Answer(int status,string json) {
			return new FakeRawAnswer { Status=status,ContentType=status==200 ? "application/json" : "application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes(json) };
		}

		///<summary>The program closed as after a send, also when no message could be made or sent: the charges were missing at the other side, and nobody was told to open the appointment again.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void FinishAndSend_NothingWasSent_TheProgramStaysOpen() {
			(bool isClosing,List<string> messages)=Finish(null);
			Assert.IsFalse(isClosing,"No message could be made.");
			StringAssert.Contains(messages.Single(),"The message for the other program was not sent");
			(isClosing,messages)=Finish(() => Answer(409,"{\"type\":\"about:blank\",\"title\":\"The message cannot be sent\",\"detail\":\"There is no DFT message type.\",\"status\":409,\"code\":\"no_message_defined\"}"));
			Assert.IsFalse(isClosing,"Refused.");
			StringAssert.Contains(messages.Single(),"were not sent to the other program. Open the appointment again to send them.");
			StringAssert.Contains(messages.Single(),"There is no DFT message type.");
		}

		[TestMethod]
		[Timeout(180000)]
		public void FinishAndSend_Sent_NowOrBefore_TheProgramCloses() {
			(bool isClosing,List<string> messages)=Finish(() => Answer(200,"{\"HL7MsgNum\":71,\"ProcNums\":[]}"));
			Assert.IsTrue(isClosing,string.Join(" | ",messages));
			Assert.AreEqual(0,messages.Count,string.Join(" | ",messages));
			FakeRawAnswer SentBefore() => Answer(409,"{\"type\":\"about:blank\",\"title\":\"The message cannot be sent\",\"detail\":\"Made-up words about a message.\",\"status\":409,\"code\":\"already_sent\"}");
			(isClosing,messages)=Finish(SentBefore);
			Assert.IsTrue(isClosing,"Nothing is left to send.");
			StringAssert.Contains(messages.Single(),"Made-up words about a message.");
			Assert.IsFalse(messages.Single().Contains("were not sent to the other program"),messages.Single());
		}

		///<summary>A procedure that had gone before, with another appointment, is not in the message. Staff read which, and the program closes as after any send.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void FinishAndSend_WithoutWhatHadGoneBefore_NamesIt() {
			List<Procedure> listProcedures=new List<Procedure>();
			foreach((long procNum,string toothNum) in new[] { (501L,"3"),(502L,"14") }) {
				listProcedures.Add(new Procedure { ProcNum=procNum,ToothNum=toothNum,Surf="O",ProcDate=new DateTime(2027,1,4) });
			}
			(bool isClosing,List<string> messages)=Finish(() => Answer(200,"{\"HL7MsgNum\":71,\"ProcNums\":[501],\"ProcNumsSentBefore\":[502]}"),listProcedures:listProcedures);
			Assert.IsTrue(isClosing);
			StringAssert.Contains(messages.Single(),"These procedures had gone before and were not sent again:");
			StringAssert.Contains(messages.Single(),"#14 O, "+new DateTime(2027,1,4).ToShortDateString());
			Assert.IsFalse(messages.Single().Contains("#3 O"),messages.Single());
		}

		///<summary>After the API's words that it was sent before, staff read "Notes PDF sent." too, though nothing went.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void NotesPdf_SaysSent_OnlyWhenItWas() {
			List<string> listMessages=Finish(() => Answer(409,"{\"type\":\"about:blank\",\"title\":\"The message cannot be sent\",\"detail\":\"Made-up words about a message.\",\"status\":409,\"code\":\"already_sent\"}"),
				method:"butPDF_Click").messages;
			StringAssert.Contains(listMessages.Single(),"Made-up words about a message.");
			listMessages=Finish(() => Answer(200,"{\"HL7MsgNum\":71,\"ProcNums\":[]}"),method:"butPDF_Click").messages;
			StringAssert.Contains(listMessages.Single(),"Notes PDF sent.");
		}
		#endregion Finish and Send

		#region The same in both ways to read
		private static void AssertSame(Func<FormApptEdit> funcMake,string askedExpected) {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				InWindow(funcMake,form => {
					Pump();
					arrayLines[i]=Describe(form);
					if(i==1) {
						Assert.AreEqual(askedExpected,rig.TakeAsked());
					}
				});
			}
			List<string> listOnlyDb=arrayLines[0].Except(arrayLines[1]).ToList();
			List<string> listOnlyApi=arrayLines[1].Except(arrayLines[0]).ToList();
			Assert.AreEqual("",string.Join("\n",listOnlyDb.Select(x => "database: "+x).Concat(listOnlyApi.Select(x => "API: "+x))));
			Assert.IsTrue(arrayLines[0].Any(x => x.StartsWith("gridProc[")));
		}

		///<summary>As the program opens it, far off the screen. Returns the milliseconds of the constructor, until Show returns (from the database it is filled then), until the answer has filled it, and of a drawing of it.</summary>
		private static double[] ShowAway(bool isApi,Action<FormApptEdit> actionBefore,Action<FormApptEdit> actionShown,Action<FormApptEdit> actionFilled) {
			List<double> listTimes=new List<double>();
			WindowRig.Run(() => {
				Stopwatch stopwatch=Stopwatch.StartNew();
				void Note() {
					listTimes.Add(stopwatch.Elapsed.TotalMilliseconds);
					stopwatch.Restart();
				}
				using FormApptEdit form=new FormApptEdit(_appointment.AptNum);
				Note();
				form.StartPosition=FormStartPosition.Manual;
				form.Location=new Point(-6000,0);
				form.ShowInTaskbar=false;
				actionBefore(form);
				stopwatch.Restart();
				form.Show();
				Note();
				actionShown(form);
				stopwatch.Restart();
				while(isApi && !IsFilled(form)) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"The window was not filled.");
					Application.DoEvents();
				}
				Application.DoEvents();
				Note();
				using(Bitmap bitmap=new Bitmap(form.Width,form.Height)) {
					form.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.Size));
				}
				Note();
				actionFilled(form);
				form.DialogResult=DialogResult.Cancel;
				form.Close();
			});
			return listTimes.ToArray();
		}

		private static IEnumerable<Control> GetAll(Control control) {
			return control.Controls.Cast<Control>().Where(x => !(x is ScreenNoticePanel)).SelectMany(x => GetAll(x).Prepend(x));
		}

		///<summary>CLICKS: until the appointment is there everything is grey, from before the controls have handles: one that has one tells Windows, and draws itself again, each time. After that each is where it is and as it is
		///when the window is filled from the database.</summary>
		[TestMethod]
		public void Everything_IsGreyBeforeItHasAHandle_AndThenAsFromTheDatabase() {
			List<string>[] arrayLines=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				int countDisabledLate=0;
				ShowAway(i==1,form => GetAll(form).ToList().ForEach(x => x.EnabledChanged+=(sender,e) => countDisabledLate+=x.IsHandleCreated && !x.Enabled && !IsFilled(form) ? 1 : 0),form => {
					if(i==1) {
						Assert.AreEqual("",string.Join(", ",GetAll(form.PanelClient).Where(x => x.Enabled).Select(x => x.Name)));
						Assert.AreEqual(0,countDisabledLate,"disabled with a handle");
					}
				},form => arrayLines[i]=GetAll(form).Select(x => x.Parent!.Name+"/"+x.Name+" "+x.Bounds+" "+x.Visible+" "+x.Enabled).OrderBy(x => x,StringComparer.Ordinal).ToList());
			}
			Assert.IsTrue(arrayLines[0].Count>60,"Controls: "+arrayLines[0].Count);
			CollectionAssert.AreEqual(arrayLines[0],arrayLines[1],string.Join(" | ",arrayLines[0].Except(arrayLines[1]).Take(4))+" => "+string.Join(" | ",arrayLines[1].Except(arrayLines[0]).Take(4)));
		}

		///<summary>The drawing pauses while the window is filled, but not where that stops at a question: a new appointment's type. The window behind it stayed as Windows had left it.</summary>
		[TestMethod]
		public void TheDrawingPauses_OnlyWhereNothingIsAsked() {
			using Rig rig=new Rig(isApi:true);
			WindowRig.Run(() => {
				bool IsAsked(bool isNew,long appointmentTypeNum) {
					using FormApptEdit form=new FormApptEdit(_appointment.AptNum) { IsNew=isNew };
					Appointment appointment=_appointment.Copy();
					appointment.AppointmentTypeNum=appointmentTypeNum;
					WindowRig.Set(form,"_appointment",appointment);
					return (bool)typeof(FormApptEdit).GetMethod("Reads_IsAskedWhileFilling",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(form,null)!;
				}
				bool isPrompt=PrefC.GetBool(PrefName.AppointmentTypeShowPrompt);
				try {
					foreach(bool isPromptOn in new[] { false,true }) {
						Prefs.UpdateBoolNoCache(PrefName.AppointmentTypeShowPrompt,isPromptOn);
						Cache.Refresh(InvalidType.Prefs);
						Assert.AreEqual(isPromptOn,IsAsked(isNew:true,0),"new");
						Assert.IsTrue(IsAsked(isNew:true,5),"new, with a type that can bring its procedures");
						Assert.IsFalse(IsAsked(isNew:false,5),"stored");
					}
				}
				finally {
					Prefs.UpdateBoolNoCache(PrefName.AppointmentTypeShowPrompt,isPrompt);
					Cache.Refresh(InvalidType.Prefs);
				}
			});
		}

		///<summary>How long the window takes to open, in stages, the median and the fastest of so many openings as OPMS_APPTEDIT_ROUNDS says, else of 10. OPMS_APPTEDIT_MEASURE: the file for the times; without it nothing is
		///measured. Far off the screen Windows draws nothing by itself, so the drawing is asked for.</summary>
		[TestMethod]
		[Timeout(600000)]
		public void Measure_Opening() {
			string file=Environment.GetEnvironmentVariable("OPMS_APPTEDIT_MEASURE")??"";
			if(file=="") {
				return;
			}
			int countRounds=int.TryParse(Environment.GetEnvironmentVariable("OPMS_APPTEDIT_ROUNDS"),NumberStyles.None,CultureInfo.InvariantCulture,out int countAsked) ? countAsked : 10;
			string[] arrayStages=new[] { "constructor","shown","filled","drawn" };
			Dictionary<bool,List<double[]>> dictTimes=new Dictionary<bool,List<double[]>> { [true]=new List<double[]>(),[false]=new List<double[]>() };
			for(int i=0;i<=countRounds;i++) {//in turn, so that both have the same other work beside them
				foreach(bool isApi in new[] { true,false }) {
					using Rig rig=new Rig(isApi);
					dictTimes[isApi].Add(ShowAway(isApi,_ => { },_ => { },_ => { }));
				}
			}
			foreach(bool isApi in new[] { true,false }) {
				double GetOf(Func<double[],double> func,int place) => dictTimes[isApi].Skip(1).Select(func).OrderBy(x => x).ElementAt(place);
				string ToLine(int place) => string.Join(", ",arrayStages.Select((x,index) => x+" "+GetOf(y => y[index],place).ToString("0",CultureInfo.InvariantCulture)))+", all "
					+GetOf(x => x.Sum(),place).ToString("0",CultureInfo.InvariantCulture);
				File.AppendAllLines(file,new[] { (isApi ? "API" : "database")+", ms","  median of "+countRounds+": "+ToLine(countRounds/2),"  fastest: "+ToLine(0) });
			}
		}

		[TestMethod]
		public void AnAppointment_IsTheSameWindow_InOneCall() {
			AssertSame(() => new FormApptEdit(_appointment.AptNum),PathOfWindow);
		}

		///<summary>The answer names the laboratory; one that is gone has no name there, and the window says so without asking.</summary>
		[TestMethod]
		public void ALabCaseWhoseLaboratoryIsGone_IsTheSameWindow_InOneCall() {
			_labCase.LaboratoryNum=_laboratory.LaboratoryNum+900;
			Crud.LabCaseCrud.Update(_labCase);
			try {
				AssertSame(() => new FormApptEdit(_appointment.AptNum),PathOfWindow);
				using Rig rig=new Rig(isApi:true);
				InWindow(() => new FormApptEdit(_appointment.AptNum),form => StringAssert.StartsWith(WindowRig.Get<Control>(form,"textLabCase").Text,"ERROR retrieving laboratory."));
			}
			finally {
				_labCase.LaboratoryNum=_laboratory.LaboratoryNum;
				Crud.LabCaseCrud.Update(_labCase);
			}
		}

		[TestMethod]
		public void ANewAppointment_IsTheSameWindow_InOneCall_AfterTheHoursThatSayWhoseItIs() {
			AssertSame(MakeNew,"/schedules/Day?SchedDate="+_dateTimeAppt.AddDays(1).ToString("yyyy-MM-dd")+"&ClinicNum=0&ProvNums="+string.Join(",",Providers.GetDeepCopy().Select(x => x.ProvNum))
				+"\n/appointments/NewEdit?PatNum="+_patient.PatNum+"&AptStatus=Scheduled&AptDate="+_dateTimeAppt.AddDays(1).ToString("yyyy-MM-dd")+"&Parts=Comms,Balances,EstPatientPortion");
		}

		///<summary>CLICKS: a double click in the schedule. Whose the new visit is, is said by the hours that are on the screen; they are asked for only without them.</summary>
		[TestMethod]
		public void ANewAppointment_WithTheHoursShown_AsksNothing() {
			using Rig rig=new Rig(isApi:true);
			rig.Kit!.Api.Documents["/schedules/Day"]=new JsonObject { ["Items"]=new JsonArray() };
			DateTime dateTime=_dateTimeAppt.AddDays(1);
			const long PROV_SCHEDULED=987654;
			Schedule MakeHours(DateTime date) => new Schedule { SchedType=ScheduleType.Provider,ProvNum=PROV_SCHEDULED,SchedDate=date,StartTime=TimeSpan.FromHours(8),StopTime=TimeSpan.FromHours(17),
				Ops=new List<long> { _operatoryNum } };
			rig.TakeAsked();
			Appointment MakeWith(List<Schedule>? listSchedules) => Appointments.MakeNewAppointment(_patient,dateTime,_operatoryNum,true,false,listSchedules!);
			Assert.AreEqual(PROV_SCHEDULED,MakeWith(new List<Schedule> { MakeHours(dateTime.Date) }).ProvNum);
			Assert.AreNotEqual(PROV_SCHEDULED,MakeWith(new List<Schedule> { MakeHours(dateTime.Date.AddDays(1)) }).ProvNum,"of another day");
			Assert.AreEqual("",rig.TakeAsked());
			MakeWith(null);
			StringAssert.StartsWith(rig.TakeAsked(),"/schedules/Day?");
		}
		#endregion The same in both ways to read

		#region Before the answer, and without one
		[TestMethod]
		public void UntilTheAnswerIsThere_NothingCanBeSaved_AndClosingAsksNothing() {
			using Rig rig=new Rig(isApi:true);
			using ManualResetEventSlim holdReads=new ManualResetEventSlim();
			rig.Practice.HoldReads=holdReads;
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				WaitUntil(() => rig.Practice.IsReading,"the question");
				Assert.IsFalse(IsFilled(form));
				Assert.IsFalse(WindowRig.Get<Control>(form,"butSave").Enabled);
				Assert.AreEqual(0,GetRows(form,"gridProc").Count);
				Close(form);
				holdReads.Set();
				Pump();
				Assert.AreEqual(PathOfWindow,rig.TakeAsked());
			},isFilledAwaited:false);
		}

		[TestMethod]
		public void WithoutAnAnswer_TheWindowSaysWhy_AndFillsByItself() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.IsDown=true;
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Control controlParent=WindowRig.Get<Control>(form,"butSave").Parent!;
				WaitUntil(() => controlParent.Controls.OfType<ScreenNoticePanel>().Single().Text.Contains("The appointment cannot be shown now."),"the reason");
				Assert.IsFalse(WindowRig.Get<Control>(form,"butSave").Enabled);
				rig.Practice.IsDown=false;
				WaitUntil(() => IsFilled(form),"the window by itself");
				Assert.IsTrue(WindowRig.Get<Control>(form,"butSave").Enabled);
				Assert.AreEqual(3,GetRows(form,"gridProc").Count);
			},isFilledAwaited:false);
		}

		[TestMethod]
		public void AnAppointmentThatIsGone_IsSaid_AndTheWindowCloses() {
			foreach(bool isApi in new[] { false,true }) {
				using Rig rig=new Rig(isApi);
				List<string> listMessages=InWindow(() => new FormApptEdit(_appointmentOther.AptNum+1000),form => {
					WaitUntil(() => form.DialogResult==DialogResult.Cancel,"the end of the window");
					Assert.IsFalse(IsFilled(form));
				},isFilledAwaited:false);//and its end, with nothing of what filling makes
				StringAssert.Contains(listMessages.Single(),"Appointment no longer exists.");
			}
		}
		#endregion Before the answer, and without one

		#region An open window
		private static void DeleteInWindow(FormApptEdit form,string name) {
			List<Procedure> listProcedures=WindowRig.Get<List<Procedure>>(form,"_listProceduresForAppointment").FindAll(x => x.ProcNum==_dictProcs[name].ProcNum);
			Assert.AreEqual(1,listProcedures.Count);
			typeof(FormApptEdit).GetMethod("Routed_DeleteProcs",FLAGS)!.Invoke(form,new object[] { listProcedures,false });
		}

		///<summary>One call: the save's answer has the window. What is typed and what is ticked stay.</summary>
		[TestMethod]
		public void ASaveInTheWindow_BringsItAnew_BesideWhatIsTyped() {
			using Rig rig=new Rig(isApi:true);
			bool isDeleted=false;
			rig.Practice.FuncMake=(aptNum,dictQuery) => {
				JsonObject jsonObject=MakeWindow(_appointment);
				if(isDeleted) {
					JsonArray jsonArray=jsonObject["Procedures"]!.AsArray();
					jsonArray.RemoveAt(1);
					jsonArray[0]!["PatientPortion"]=45m;//only the answer can know
				}
				return jsonObject;
			};
			foreach(Procedure procedure in _dictProcs.Values) {
				rig.Kit!.Api.Documents[ProceduresApiKit.PathOf(procedure.ProcNum)]=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),procedure);
			}
			string? eTagSent=null;
			rig.Kit!.Api.Serve(ApiOperations.DeleteProcedures,call => {
				isDeleted=true;
				eTagSent=(string?)call.Body["ETags"]!.AsObject().Single().Value;
				rig.Practice.Change();
				return new JsonObject { ["Deleted"]=AppointmentsApiKit.Nums(_dictProcs["Free"].ProcNum),["Skipped"]=new JsonArray(),["AptNumsDeleted"]=new JsonArray() };
			});
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Pump();
				rig.TakeAsked();
				Control controlNote=WindowRig.Get<Control>(form,"textNote");
				controlNote.Text="Typed meanwhile";
				DeleteInWindow(form,"Free");
				Assert.AreEqual(2,GetRows(form,"gridProc").Count,"at once");
				WaitUntil(() => GetPortion(form)=="45.00","the answer's amount");
				Assert.AreEqual("Typed meanwhile",controlNote.Text);
				Assert.AreEqual(1,WindowRig.Get<GridOD>(form,"gridProc").SelectedIndices.Length);
				Pump();
				Assert.AreEqual("POST /procedurelogs/Remove",rig.TakeAsked(),"The versions are the window's: nothing before the save, and nothing after it.");
				Assert.AreEqual("\"p"+_dictProcs["Free"].ProcNum+"\"",eTagSent);
			});
		}

		///<summary>READS-APPT, part 8: what Quick Add and an appointment type enter goes with its code, tooth, provider and clinic; no coverage and no fee is read, and the row has the fee of the answer.</summary>
		[TestMethod]
		public void QuickAddAndTheAppointmentType_SendWhatWasChosen_AndReadNoCoverage() {
			using Rig rig=new Rig(isApi:true);
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode(_dictProcs["Free"].CodeNum);
			List<string> listSent=new List<string>();
			long procNum=9000;
			rig.Kit!.Api.Serve(ApiOperations.CreateProcedures,call => {
				JsonArray jsonArray=new JsonArray();
				foreach(JsonNode? jsonNode in call.Body["Entries"]!.AsArray()) {
					listSent.Add(string.Join(",",jsonNode!.AsObject().Select(x => x.Key).Except(new[] { "Surf","ToothRange","Priority","DateTP","ProcDate" }).OrderBy(x => x,StringComparer.Ordinal))+" "+(string?)jsonNode["ToothNum"]
						+" "+(long)jsonNode["ProvNum"]!);
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),new Procedure { PatNum=_patient.PatNum,ProcStatus=ProcStat.TP,ProcDate=DateTime.Today,DateTP=DateTime.Today });
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonNode.AsObject()) {
						jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					jsonObject["ProcNum"]=++procNum;
					jsonObject["ProcFee"]=77m;
					jsonArray.Add((JsonNode)jsonObject);
				}
				return new JsonObject { ["Items"]=jsonArray };
			});
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Pump();
				List<Procedure> listProceduresShown=WindowRig.Get<List<Procedure>>(form,"_listProceduresForAppointment");
				List<Procedure> listProceduresAdded=new List<Procedure>();
				List<string> listCommands=ClaimWindowRig.Listen(() => {
					typeof(FormApptEdit).GetMethod("Reads_NeedCoverageForEntry",FLAGS)!.Invoke(form,null);
					listProceduresAdded=ApptEdit.QuickAddProcs(_appointment,WindowRig.Get<Patient>(form,"_patient"),new List<string> { procedureCode.ProcCode+"#8" },31,32,null,null,null,null);
					Appointments.ApptTypeMissingProcHelper(_appointment,new AppointmentType { CodeStr=procedureCode.ProcCode+","+procedureCode.ProcCode+","+procedureCode.ProcCode+","+procedureCode.ProcCode,Pattern="" },
						listProceduresShown.ToList(),WindowRig.Get<Patient>(form,"_patient"));
				});
				Assert.AreEqual(77d,listProceduresAdded.Single().ProcFee);
				Assert.AreEqual("8",listProceduresAdded.Single().ToothNum);
				CollectionAssert.AreEqual(new string[0],listCommands.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x,@"(FROM|JOIN) (fee|insplan|inssub|patplan|benefit|claimproc|discountplan\w*|substitutionlink|patient)\b",
					System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray());
			});
			long provNumFirst=procedureCode.IsHygiene ? 32 : 31;
			Assert.AreEqual("ClinicNum,CodeNum,ProcStatus,ProvNum,ToothNum 8 "+provNumFirst,listSent[0]);
			Assert.IsTrue(listSent.Count>1 && listSent.Skip(1).All(x => x.EndsWith(" "+(procedureCode.IsHygiene && _appointment.ProvHyg!=0 ? _appointment.ProvHyg : _appointment.ProvNum),StringComparison.Ordinal)),string.Join(" | ",listSent));
		}

		///<summary>Add: the fee comes from the API, and neither the coverage nor the fees are read before the procedure's window opens.</summary>
		[TestMethod]
		public void Add_TakesTheFeeFromTheApi_AndReadsNoCoverage() {
			using Rig rig=new Rig(isApi:true);
			long codeNum=_dictProcs["Free"].CodeNum;
			rig.Kit!.Api.Serve(ApiOperations.LookupFee,call => new JsonObject { ["CodeNum"]=codeNum,["Amount"]=81.5m,["FeeSched"]=3 });
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Pump();
				object? composed=null;
				List<string> listCommands=ClaimWindowRig.Listen(() => composed=typeof(FormApptEdit).GetMethod("Reads_ComposeProc",FLAGS)!.Invoke(form,new object[] { codeNum }));
				(Procedure procedure,Family family)=((Procedure,Family))composed!;
				Assert.AreEqual(81.5,procedure.ProcFee);
				Assert.AreEqual(codeNum+" "+_patient.PatNum+" "+ProcStat.TP,procedure.CodeNum+" "+procedure.PatNum+" "+procedure.ProcStatus);
				Assert.IsNotNull(family.GetPatient(_patient.PatNum));
				CollectionAssert.AreEqual(new string[0],listCommands.Where(x => System.Text.RegularExpressions.Regex.IsMatch(x,@"(FROM|JOIN) (fee|insplan|inssub|patplan|benefit|claimproc|discountplan\w*|substitutionlink|procedurelog)\b",
					System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToArray());
			});
		}

		///<summary>The clinic that is chosen in the window is that of what Quick Add and the appointment type enter then, before Save. It was the clinic that the appointment had when the window opened. From the database, with the fees:
		///BPAYTests.ClinicOfAppointmentProcsTests.</summary>
		[TestMethod]
		public void QuickAddAndTheAppointmentType_SendTheClinicThatTheWindowShows() {
			using Rig rig=new Rig(isApi:true);
			long clinicNum=Crud.ClinicCrud.Insert(new Clinic { Description="Sample Clinic",Abbr="Sample Clinic" });
			try {
				Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,false);
				Cache.Refresh(InvalidType.AllLocal);
				string procCode=ProcedureCodes.GetProcCode(_dictProcs["Free"].CodeNum).ProcCode;
				List<long?> listClinicNumsSent=new List<long?>();
				int countRequests=0;
				long procNum=9100;
				rig.Kit!.Api.Serve(ApiOperations.CreateProcedures,call => {
					countRequests++;
					JsonArray jsonArray=new JsonArray();
					foreach(JsonNode? jsonNode in call.Body["Entries"]!.AsArray()) {
						listClinicNumsSent.Add((long?)jsonNode!["ClinicNum"]);
						JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Procedure>(),new Procedure { PatNum=_patient.PatNum,ProcStatus=ProcStat.TP,ProcDate=DateTime.Today,DateTP=DateTime.Today });
						foreach(KeyValuePair<string,JsonNode?> keyValuePair in jsonNode.AsObject()) {
							jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
						}
						jsonObject["ProcNum"]=++procNum;
						jsonArray.Add((JsonNode)jsonObject);
					}
					return new JsonObject { ["Items"]=jsonArray };
				});
				InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Pump();
					WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinic").ClinicNumSelected=clinicNum;
					WindowRig.Call(form,"ComboClinic_SelectionChangeCommitted");
					WindowRig.Set(form,"_isClickLocked",false);
					WindowRig.Set(form,"_listDefsApptProcsQuickAdd",new List<Def> { new Def { ItemName="Sample",ItemValue=procCode } });
					OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listQuickAdd");
					listBox.Items.Clear();
					listBox.Items.Add("Sample");
					WindowRig.CallWith(form,"listQuickAdd_MouseDown",new MouseEventArgs(MouseButtons.Left,1,5,8,0));
					Assert.AreEqual(1,countRequests,"Quick Add");
					OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboApptType");
					comboBox.Items.AddList(new List<AppointmentType> { new AppointmentType { AppointmentTypeNum=77,AppointmentTypeName="Sample visit",Pattern="//XX//",CodeStrRequired="",BlockoutTypes="",
						CodeStr=string.Join(",",Enumerable.Repeat(procCode,6)) } },x => x.AppointmentTypeName);
					comboBox.SetSelectedKey<AppointmentType>(77,x => x.AppointmentTypeNum,x => "");
					WindowRig.Call(form,"comboApptType_SelectionChangeCommitted");
					Assert.AreEqual(2,countRequests,"The appointment type");
					Assert.AreEqual("//XX//",WindowRig.Get<Appointment>(form,"_appointment").Pattern,"The type's pattern still goes to the appointment.");
					Assert.AreEqual(_appointment.ClinicNum,WindowRig.Get<Appointment>(form,"_appointment").ClinicNum,"Its clinic only with Save.");
				});
				Assert.IsTrue(listClinicNumsSent.Count>1 && listClinicNumsSent.TrueForAll(x => x==clinicNum),string.Join(", ",listClinicNumsSent));
			}
			finally {
				Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,true);
				Crud.ClinicCrud.Delete(clinicNum);
				Cache.Refresh(InvalidType.AllLocal);
			}
		}

		#region A visit that has to be broken first
		///<summary>With "Force users to break scheduled appointments before rescheduling": the question missed or cancelled, closed, leaves the visit scheduled. Answered, the answer goes with the save also in a practice
		///without the codes of the broken procedures; without it the save was refused.</summary>
		[TestMethod]
		public void ToTheUnscheduledList_TheQuestionClosedChangesNothing_AndItsAnswerIsSaved_WithoutTheCodes() {
			using Rig rig=new Rig(isApi:true);
			List<JsonObject> listBodies=new List<JsonObject>();
			rig.Kit!.Api.Serve(ApiOperations.SaveAppointmentEdit,call => {
				listBodies.Add((JsonObject)call.Body.DeepClone());
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),_appointment);
				jsonObject["AptStatus"]="UnschedList";
				return new JsonObject { ["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),["ProcNumsScheduled"]=new JsonArray(),["ProcNumsElsewhere"]=new JsonArray(),
					["Warnings"]=new JsonArray(),["Appointment"]=jsonObject };
			},call => null!);
			bool isRequired=PrefC.GetBool(PrefName.BrokenApptRequiredOnMove);
			Prefs.UpdateBoolNoCache(PrefName.BrokenApptRequiredOnMove,true);
			Cache.Refresh(InvalidType.Prefs);
			try {
				InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					OpenPmsDental.UI.ComboBox comboStatus=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus");
					comboStatus.SetSelectedEnum(ApptStatus.UnschedList);
					WindowRig.Call(form,"comboStatus_SelectionChangeCommitted");//the rig closes the question
					Assert.AreEqual(ApptStatus.Scheduled,comboStatus.GetSelected<ApptStatus>());
					comboStatus.SetSelectedEnum(ApptStatus.UnschedList);
					WindowRig.Set(form,"_isBrokenMissed",true);//what the question gives, where there is no code to give
					Assert.IsTrue(Save(form));
				});
			}
			finally {
				Prefs.UpdateBoolNoCache(PrefName.BrokenApptRequiredOnMove,isRequired);
				Cache.Refresh(InvalidType.Prefs);
			}
			Assert.AreEqual("Missed",(string?)listBodies.Single()["Broken"]!["BreakType"]);
			Assert.AreEqual("UnschedList",(string?)listBodies[0]["Appointment"]!["AptStatus"]);
		}

		///<summary>The first Save broke the visit, and its answer was lost; the second one was refused; then the other one of Broken and Unscheduled is chosen, or the Unscheduled List for the broken one. It is broken, and charged,
		///once, and goes where the user wants it. The user is told of the broken procedure
		///once, with the refusal, as the window can be closed after it.</summary>
		[TestMethod]
		public void BrokenBySaveWithoutAnswer_ThenRefused_ThenChangedAgain_IsBrokenOnce() {
			foreach((ApptStatus statusFirst,ApptStatus statusLast,ApptBreakSelection selectionLast,string statusSent) in new[] {
				(ApptStatus.Broken,ApptStatus.UnschedList,ApptBreakSelection.Unsched,"UnschedList"),
				(ApptStatus.Broken,ApptStatus.Broken,ApptBreakSelection.Unsched,"UnschedList"),
				(ApptStatus.UnschedList,ApptStatus.Broken,ApptBreakSelection.None,"Broken"),
				(ApptStatus.Broken,ApptStatus.Scheduled,ApptBreakSelection.None,"Scheduled"),
			}) {
				string what=statusFirst+", then "+statusLast+" "+selectionLast;
				using Rig rig=new Rig(isApi:true);
				string path="/appointments/"+_appointment.AptNum;
				JsonObject stored=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),_appointment);
				rig.Kit!.Api.Documents[path]=stored;
				rig.Practice.FuncMake=(aptNumAsked,dictQuery) => MakeWindow((Appointment)ApiRowValues.FromJson(ApiRowTables.Get<Appointment>(),stored,"test"));
				List<JsonObject> listBodies=new List<JsonObject>();
				rig.Kit.Api.Serve(ApiOperations.SaveAppointmentEdit,call => {
					listBodies.Add((JsonObject)call.Body.DeepClone());
					if(listBodies.Count==2) {
						throw new FakeSetupListsApi.Refusal(422,"validation_failed","Not now.");
					}
					stored=(JsonObject)stored.DeepClone();
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body["Appointment"]!.AsObject()) {
						stored[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					rig.Kit.Api.Documents[path]=stored;
					rig.Practice.Change();
					return new JsonObject { ["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),["ProcNumsScheduled"]=new JsonArray(),["ProcNumsElsewhere"]=new JsonArray(),
						["Warnings"]=new JsonArray(),["Appointment"]=stored.DeepClone() };
				},call => null!);
				bool isRequired=PrefC.GetBool(PrefName.BrokenApptRequiredOnMove);
				Prefs.UpdateBoolNoCache(PrefName.BrokenApptRequiredOnMove,true);
				Cache.Refresh(InvalidType.Prefs);
				AppointmentL.FuncShowBrokenOverride=x => true;
				List<string> listMessages;
				try {
					listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
						Pump();
						OpenPmsDental.UI.ComboBox comboStatus=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus");
						comboStatus.SetSelectedEnum(statusFirst);
						WindowRig.Set(form,"_isBrokenMissed",true);
						WindowRig.Set(form,"_procedureCodeBroken",new ProcedureCode { CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcCode="D9986" });//without a code none is charted
						rig.Kit.Api.CountAnswersToLose=3;//and of the retries
						Assert.IsFalse(Save(form));
						rig.Kit.Api.CountAnswersToLose=0;
						Pump(1000);
						WindowRig.Get<Control>(form,"textNote").Text="Called";
						Assert.IsFalse(Save(form));//the first is there; this one is refused
						Pump(1000);
						comboStatus.SetSelectedEnum(statusLast);
						WindowRig.Set(form,"_apptBreakSelection",selectionLast);
						Assert.IsTrue(Save(form));
					});
				}
				finally {
					AppointmentL.FuncShowBrokenOverride=null;
					Prefs.UpdateBoolNoCache(PrefName.BrokenApptRequiredOnMove,isRequired);
					Cache.Refresh(InvalidType.Prefs);
				}
				Assert.AreEqual(3,listBodies.Count,what);
				CollectionAssert.AreEqual(new[] { true,false,false },listBodies.Select(x => x["Broken"]!=null && (bool?)x["Broken"]!["IsProcedureCharted"]!=false).ToArray(),what+": charged once");
				Assert.AreEqual(statusSent=="Broken",listBodies[2]["Broken"]!=null,what);
				Assert.AreEqual(statusSent,(string?)listBodies[2]["Appointment"]!["AptStatus"],what);
				Assert.AreEqual("Called",(string?)listBodies[2]["Appointment"]!["Note"]);
				Assert.AreEqual(3,listMessages.Count,what+", no answer, the refusal and the break: "+string.Join("\n",listMessages));
				StringAssert.Contains(listMessages[2],"Your first Save broke this appointment.");
			}
		}

		///<summary>A new appointment is set to Broken, and Lab stores it: the save that closes the window asks nothing more of the break, and sends none. Sent to the Unscheduled List meanwhile, it goes there.</summary>
		[TestMethod]
		public void ANewAppointment_BrokenWhileTheWindowStaysOpen_IsBrokenOnce() {
			foreach(bool isUnscheduledAfter in new[] { false,true }) {
				using Rig rig=new Rig(isApi:true);
				List<JsonObject> listBodies=new List<JsonObject>();
				rig.Kit!.Api.Serve(ApiOperations.SaveAppointmentEdit,call => {
					listBodies.Add((JsonObject)call.Body.DeepClone());
					JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),_appointment);
					jsonObject["AptStatus"]=(string?)call.Body["Appointment"]!["AptStatus"]??"Broken";
					rig.Kit.Api.Documents["/appointments/"+_appointment.AptNum]=jsonObject;
					rig.Practice.Change();
					return new JsonObject { ["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),["ProcNumsScheduled"]=new JsonArray(),["ProcNumsElsewhere"]=new JsonArray(),
						["Warnings"]=new JsonArray(),["Appointment"]=jsonObject.DeepClone() };
				},call => (long?)call.Body["AptNum"]==null ? "" : null!);
				InWindow(MakeNew,form => {
					Pump();
					Invert(form,"Attached");//a new appointment is not saved without a procedure (ApptsRequireProc), and the answer after the save has this one on it
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Broken);
					WindowRig.Set(form,"_isBrokenMissed",true);
					Assert.IsTrue(Save(form,isClosing:false));
					Pump(1000);
					if(isUnscheduledAfter) {
						WindowRig.Set(form,"_apptBreakSelection",ApptBreakSelection.Unsched);
					}
					Assert.IsTrue(Save(form));
				});
				Assert.AreEqual(2,listBodies.Count);
				Assert.AreEqual("Missed",(string?)listBodies[0]["Broken"]!["BreakType"]);
				Assert.IsNull(listBodies[1]["Broken"]);
				Assert.AreEqual(isUnscheduledAfter ? "UnschedList" : null,(string?)listBodies[1]["Appointment"]!["AptStatus"]);
			}
		}
		#endregion A visit that has to be broken first

		#region What others do with the procedures
		///<summary>The stored appointment of each procedure of the window's answer, by the test's names; null: on none. One that is not in it is deleted.</summary>
		private static JsonObject MakeWindowWith(Dictionary<string,long?> dictAptNums,Appointment? appointment=null) {
			JsonObject jsonObject=MakeWindow(appointment??_appointment);
			jsonObject["Procedures"]=ScreenPractice.ToArray(dictAptNums.Select(x => {
				JsonObject jsonObjectProc=MakeProcedure(_dictProcs[x.Key],50);
				jsonObjectProc["AptNum"]=x.Value;
				return jsonObjectProc;
			}));
			return jsonObject;
		}

		private static void Invert(FormApptEdit form,string name) {
			GridOD grid=WindowRig.Get<GridOD>(form,"gridProc");
			WindowRig.CallThis(form,"InvertCurProcSelected",grid.ListGridRows.FindIndex(x => ((Procedure)x.Tag).ProcNum==_dictProcs[name].ProcNum));
		}

		private static bool Save(FormApptEdit form,bool isClosing=true) {
			return (bool)typeof(FormApptEdit).GetMethod("UpdateListAndDB",FLAGS)!.Invoke(form,new object[] { isClosing,false,false })!;
		}

		///<summary>Each save's procedures go to listSent, by the test's names. actionFail: throws for a save that fails.</summary>
		private static void ServeSave(Rig rig,List<string> listSent,Action? actionFail=null) {
			rig.Kit!.Api.Serve(ApiOperations.SaveAppointmentEdit,call => {
				listSent.Add(string.Join(",",call.Body["ProcNums"]!.AsArray().Select(x => _dictProcs.Single(y => y.Value.ProcNum==(long)x!).Key).OrderBy(x => x,StringComparer.Ordinal)));
				actionFail?.Invoke();
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),_appointment);
				if((string?)call.Body["Appointment"]!["AptStatus"] is string aptStatus) {
					jsonObject["AptStatus"]=aptStatus;
				}
				rig.Practice.Change();
				return new JsonObject { ["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),["ProcNumsScheduled"]=new JsonArray(),["ProcNumsElsewhere"]=new JsonArray(),
					["Warnings"]=new JsonArray(),["Appointment"]=jsonObject };
			},call => null!);//the version is not what these tests are about
		}

		///<summary>While the window is open somebody puts a procedure on the appointment, takes one off, or deletes one. The save sent what was ticked: it undid the first two, and was refused for the third.</summary>
		[TestMethod]
		public void WhatOthersDidWithTheProcedures_Stays_AndTheUsersOwnChoiceToo() {
			long aptNum=_appointment.AptNum;
			long aptNumOther=_appointmentOther.AptNum;
			//What the user ticks or unticks, what is stored then, what is sent, and whether something is said
			foreach((string own,Dictionary<string,long?> dictNow,string sent,bool isTold) in new (string,Dictionary<string,long?>,string,bool)[] {
				("",new Dictionary<string,long?> { ["Attached"]=aptNum,["Free"]=aptNum,["Elsewhere"]=aptNumOther },"Attached,Free",false),//put on it
				("Attached",new Dictionary<string,long?> { ["Attached"]=aptNum,["Free"]=aptNum,["Elsewhere"]=aptNumOther },"Free",false),//put on it, and the user takes the other off
				("Free",new Dictionary<string,long?> { ["Attached"]=null,["Free"]=null,["Elsewhere"]=aptNumOther },"Free",false),//taken off, and the user puts the other on
				("Free",new Dictionary<string,long?> { ["Attached"]=aptNum,["Elsewhere"]=aptNumOther },"Attached",true),//the one the user ticked is deleted
				("Attached",new Dictionary<string,long?> { ["Free"]=aptNum,["Elsewhere"]=aptNumOther },"Free",false),//the one the user unticked is deleted
			}) {
				using Rig rig=new Rig(isApi:true);
				bool isChanged=false;
				rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isChanged ? MakeWindowWith(dictNow) : MakeWindow(_appointment);
				List<string> listSent=new List<string>();
				ServeSave(rig,listSent);
				string what=own+" / "+string.Join(",",dictNow.Select(x => x.Key+"="+x.Value));
				List<string> listMessages=InWindow(() => new FormApptEdit(aptNum),form => {
					Pump();
					if(own!="") {
						Invert(form,own);
					}
					isChanged=true;
					rig.Happens("procedure.updated",_dictProcs["Free"].ProcNum);
					WaitUntil(() => WindowRig.Get<bool>(form,"_isChangedElsewhere"),"the news");
					Assert.IsTrue(Save(form),what);
				});
				Assert.AreEqual(sent,string.Join(" | ",listSent),what);
				Assert.AreEqual(isTold ? 1 : 0,listMessages.Count,what+": "+string.Join("\n",listMessages));
				if(isTold) {
					StringAssert.Contains(listMessages[0],ProcedureCodes.GetProcCode(_dictProcs[own].CodeNum).ProcCode+" #3");
				}
			}
		}

		///<summary>Deleted between the window's reading and its save: the API refuses the number as not found. The user is told so, and the next Save takes it off and names it.</summary>
		[TestMethod]
		public void AProcedureDeletedJustBeforeTheSave_IsTakenOffWithTheNextSave() {
			using Rig rig=new Rig(isApi:true);
			bool isDeleted=false;
			rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isDeleted ? MakeWindowWith(new Dictionary<string,long?> { ["Attached"]=_appointment.AptNum,["Elsewhere"]=_appointmentOther.AptNum }) : MakeWindow(_appointment);
			List<string> listSent=new List<string>();
			ServeSave(rig,listSent,() => {
				if(!isDeleted) {
					isDeleted=true;
					throw new FakeSetupListsApi.Refusal(400,"validation_failed","The request is not valid.",x => x["errors"]=new JsonArray(new JsonObject { ["field"]="ProcNums",["message"]="No such procedure.",["code"]="not_found" }));
				}
			});
			List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Pump();
				Invert(form,"Free");
				Assert.IsFalse(Save(form));
				Assert.IsTrue(Save(form));
			});
			Assert.AreEqual("Attached,Free | Attached",string.Join(" | ",listSent));
			Assert.AreEqual(2,listMessages.Count,string.Join("\n",listMessages));
			StringAssert.Contains(listMessages[0],"was deleted on another computer");
			StringAssert.Contains(listMessages[1],ProcedureCodes.GetProcCode(_dictProcs["Free"].CodeNum).ProcCode);
		}

		///<summary>A procedure that the user has not seen is never completed, and so billed: it is shown, and saved with the next Save. Also when a save before that was refused for something else: it had taken the procedure
		///in without a word, and the visit was completed with it.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AVisitSetComplete_WithAProcedurePutOnItElsewhere_IsSavedWithTheNextSave(bool isRefusedBefore) {
			using Rig rig=new Rig(isApi:true);
			bool isChanged=false;
			rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isChanged ? MakeWindowWith(new Dictionary<string,long?> { ["Attached"]=_appointment.AptNum,["Free"]=_appointment.AptNum,["Elsewhere"]=_appointmentOther.AptNum })
				: MakeWindow(_appointment);
			List<string> listSent=new List<string>();
			ServeSave(rig,listSent);
			PrefName[] arrayPrefNames=new[] { PrefName.ApptAllowFutureComplete,PrefName.FutureTransDatesAllowed };//the visit is of a later day
			bool[] arrayBefore=arrayPrefNames.Select(x => PrefC.GetBool(x)).ToArray();
			foreach(PrefName prefName in arrayPrefNames) {
				Prefs.UpdateBoolNoCache(prefName,true);
			}
			Cache.Refresh(InvalidType.Prefs);
			List<string> listMessages;
			try {
				listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Pump();
					isChanged=true;
					rig.Happens("procedure.updated",_dictProcs["Free"].ProcNum);
					WaitUntil(() => WindowRig.Get<bool>(form,"_isChangedElsewhere"),"the news");
					if(isRefusedBefore) {
						Control controlArrived=WindowRig.Get<Control>(form,"textTimeArrived");
						string arrived=controlArrived.Text;
						controlArrived.Text="no time";
						Assert.IsFalse(Save(form));
						controlArrived.Text=arrived;
						Pump();
					}
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Complete);
					Assert.IsFalse(Save(form));
					Assert.AreEqual(0,listSent.Count,"Nothing is saved yet.");
					Assert.AreEqual(2,WindowRig.Get<GridOD>(form,"gridProc").SelectedIndices.Length,"It is shown.");
					Assert.IsTrue(Save(form));
				});
			}
			finally {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					Prefs.UpdateBoolNoCache(arrayPrefNames[i],arrayBefore[i]);
				}
				Cache.Refresh(InvalidType.Prefs);
			}
			Assert.AreEqual("Attached,Free",listSent.Single());
			Assert.AreEqual(isRefusedBefore ? 2 : 1,listMessages.Count,string.Join("\n",listMessages));
			if(isRefusedBefore) {
				StringAssert.Contains(listMessages[0],"Time Arrived invalid.");
			}
			StringAssert.Contains(listMessages.Last(),"Nothing was saved yet");
			StringAssert.Contains(listMessages.Last(),"was put on this appointment");
		}

		///<summary>The visit is of a later day: it can be completed, and its procedures with it.</summary>
		private static void WithFutureCompletions(Action action) {
			PrefName[] arrayPrefNames=new[] { PrefName.ApptAllowFutureComplete,PrefName.FutureTransDatesAllowed };
			bool[] arrayBefore=arrayPrefNames.Select(x => PrefC.GetBool(x)).ToArray();
			foreach(PrefName prefName in arrayPrefNames) {
				Prefs.UpdateBoolNoCache(prefName,true);
			}
			Cache.Refresh(InvalidType.Prefs);
			try {
				action();
			}
			finally {
				for(int i=0;i<arrayPrefNames.Length;i++) {
					Prefs.UpdateBoolNoCache(arrayPrefNames[i],arrayBefore[i]);
				}
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>The window's answer after a colleague did something with one of its procedures. action gets the procedure of the answer; null: it is deleted.</summary>
		private static JsonObject MakeWindowAfter(string name,Action<JsonObject>? action,Appointment? appointment=null) {
			JsonObject jsonObject=MakeWindow(appointment??_appointment);
			JsonArray jsonArray=jsonObject["Procedures"]!.AsArray();
			JsonObject jsonObjectProc=jsonArray.Select(x => x!.AsObject()).Single(x => ((long)x["ProcNum"]!)==_dictProcs[name].ProcNum);
			if(action==null) {
				jsonArray.Remove(jsonObjectProc);
			}
			else {
				action(jsonObjectProc);
			}
			return jsonObject;
		}

		private static string GetLine(string name,string happened) {
			return ProcedureCodes.GetProcCode(_dictProcs[name].CodeNum).ProcCode+(_dictProcs[name].ToothNum=="" ? "" : " #"+_dictProcs[name].ToothNum)+" Sample exam: "+happened;
		}

		///<summary>A colleague's change of a procedure, which no event has told yet, and the visit is set complete or broken: nothing is sent, so nothing is attached or charged. One message names the procedure and what
		///happened, the grid shows it, what was typed stays, and the next Save goes by what is shown. The window went by its old ticks when it thought that it was up to date: the one that was taken off was attached
		///again and charged, and one that was completed or got another fee or provider was completed unseen.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void AVisitCompletedOrBroken_AfterAColleaguesChange_IsSavedOnlyWhenItWasSeen() {
			WithFutureCompletions(() => {
				foreach((ApptStatus apptStatus,string name,Action<JsonObject>? action,string happened,string sent) in new (ApptStatus,string,Action<JsonObject>?,string,string)[] {
					(ApptStatus.Complete,"Attached",x => x["AptNum"]=null,"was taken off this appointment","Free"),
					(ApptStatus.Complete,"Attached",null,"was deleted, or is on another appointment now, and is taken off this one","Free"),
					(ApptStatus.Complete,"Attached",x => x["ProcStatus"]="C","was set complete","Attached,Free"),
					(ApptStatus.Complete,"Elsewhere",x => x["AptNum"]=_appointment.AptNum,"was put on this appointment","Attached,Elsewhere,Free"),
					(ApptStatus.Complete,"Attached",x => x["ProcFee"]=150,"fee 150.00 (before: 100.00)","Attached,Free"),
					(ApptStatus.Complete,"Attached",x => x["ProvNum"]=_provNumOther,"provider DocF (before: DocE)","Attached,Free"),
					(ApptStatus.Complete,"Free",x => x["ProcFee"]=75,"fee 75.00 (before: 50.00)","Attached,Free"),//one that the user ticked just now
					(ApptStatus.Broken,"Attached",x => x["AptNum"]=null,"was taken off this appointment","Free"),
				}) {
					string what=apptStatus+", "+name+" "+happened;
					using Rig rig=new Rig(isApi:true);
					bool isChanged=false;
					rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isChanged ? MakeWindowAfter(name,action) : MakeWindow(_appointment);
					List<string> listSent=new List<string>();
					ServeSave(rig,listSent);
					List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
						Pump();
						Invert(form,"Free");
						WindowRig.Get<Control>(form,"textNote").Text="Typed here";
						WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(apptStatus);
						WindowRig.Set(form,"_isBrokenMissed",true);//what the question of a break gives, where there is no code to give
						isChanged=true;
						Assert.IsFalse(Save(form),what);
						Assert.AreEqual(0,listSent.Count,what+": nothing is sent");
						Assert.AreEqual("Typed here",WindowRig.Get<Control>(form,"textNote").Text,what);
						Assert.AreEqual(sent,string.Join(",",WindowRig.Get<GridOD>(form,"gridProc").SelectedTags<Procedure>().Select(x => _dictProcs.Single(y => y.Value.ProcNum==x.ProcNum).Key).OrderBy(x => x,StringComparer.Ordinal)),
							what+": the window shows it");
						Assert.IsTrue(Save(form),what);
					});
					Assert.AreEqual(sent,string.Join(" | ",listSent),what);
					Assert.AreEqual(1,listMessages.Count,what+": "+string.Join("\n",listMessages));
					StringAssert.Contains(listMessages[0],GetLine(name,happened),what);
					StringAssert.Contains(listMessages[0],"Nothing was saved yet",what);
				}
			});
		}

		///<summary>The save that completes the visit fails without an answer, and is not stored; a colleague changes a procedure; Save is clicked again. The kept request went out again word for word before anything was read:
		///the procedure that was taken off meanwhile was completed with it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACompletionThatNeverArrived_IsNotSentAgain_BeforeAColleaguesChangeIsSeen() {
			WithFutureCompletions(() => {
				foreach((Action<JsonObject> action,string happened,string stored,bool isOtherVersion,string word) in new (Action<JsonObject>,string,string,bool,string)[] {
					(x => x["AptNum"]=null,"was taken off this appointment","Free",true,"Your last save got no answer"),//its description is another, so the kept request goes and is refused
					(x => x["ProcFee"]=150,"fee 150.00 (before: 100.00)","Attached,Free",false,"Nothing was saved yet"),
				}) {
					using Rig rig=new Rig(isApi:true);
					bool isDown=true;
					bool isChanged=false;
					rig.Practice.FuncMake=(aptNumAsked,dictQuery) => {
						JsonObject jsonObject=isChanged ? MakeWindowAfter("Attached",action) : MakeWindow(_appointment);
						if(isChanged && isOtherVersion) {
							jsonObject["Appointment"]!["ETag"]="\"another\"";
						}
						return jsonObject;
					};
					List<string> listSent=new List<string>();
					ServeSave(rig,listSent,() => {
						string sent=listSent.Last();
						if(isDown) {
							listSent.RemoveAt(listSent.Count-1);
							throw new FakeSetupListsApi.Refusal(500,"internal_error","It failed.");
						}
						if(stored=="Free" && sent.Contains("Attached",StringComparison.Ordinal)) {//the version of the kept request: the description of the procedures is another since
							listSent.RemoveAt(listSent.Count-1);
							throw new FakeSetupListsApi.Refusal(412,"precondition_failed","It changed.");
						}
					});
					List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
						Pump();
						Invert(form,"Free");
						WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Complete);
						Assert.IsFalse(Save(form),happened);
						isDown=false;
						isChanged=true;
						Assert.IsFalse(Save(form),happened);
						Assert.AreEqual(0,listSent.Count,happened+": nothing is stored before it was seen");
						Assert.IsTrue(Save(form),happened);
					});
					Assert.AreEqual(stored,string.Join(" | ",listSent),happened);
					Assert.AreEqual(2,listMessages.Count,happened+", of the failed save and of the change: "+string.Join("\n",listMessages));
					StringAssert.Contains(listMessages[1],GetLine("Attached",happened));
					StringAssert.Contains(listMessages[1],word);
				}
			});
		}

		///<summary>The save that completes or breaks the visit gets no answer, and the user then wants it to stay scheduled. When it never arrived, it is not sent any more: it went first, and completed and charged the visit, before
		///the new one set it back. When it is stored, its answer is fetched, and the visit is set back. When nobody can say, nothing goes.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ACompletionWithoutAnAnswer_AndThenScheduled_NeverCompletesTheVisit() {
			WithFutureCompletions(() => {
				foreach((ApptStatus apptStatus,bool isStored,bool isReadable,bool isWithAnswer) in new[] { (ApptStatus.Complete,false,true,false),(ApptStatus.Broken,false,true,false),(ApptStatus.Complete,true,true,false),
					(ApptStatus.Complete,false,false,false),(ApptStatus.Complete,false,true,true) })
				{
					//isWithAnswer: the first Save has the version of the appointment as it is read by itself, the row's and that of the answer; the window's answer has the row's alone
					string what=apptStatus+", stored: "+isStored+", readable: "+isReadable+", the longer version: "+isWithAnswer;
					bool isFirstTried=false;
					using Rig rig=new Rig(isApi:true);
					Appointment appointmentNow=_appointment.Copy();
					bool isDown=!isStored;
					rig.Practice.FuncMake=(aptNumAsked,dictQuery) => {
						JsonObject jsonObject=MakeWindow(appointmentNow);
						if(isWithAnswer && !isFirstTried) {
							jsonObject["Appointment"]!["ETag"]="\"a"+_appointment.AptNum+".0123456789abcdef01234567\"";
						}
						return jsonObject;
					};
					List<string> listStored=new List<string>();
					rig.Kit!.Api.Documents["/appointments/"+_appointment.AptNum]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),_appointment);
					rig.Kit.Api.Serve(ApiOperations.SaveAppointmentEdit,call => {
						if(isDown) {
							throw new FakeSetupListsApi.Refusal(500,"internal_error","It failed.");
						}
						JsonNode? status=call.Body["Appointment"]!["AptStatus"];
						listStored.Add(((string?)status??"as it is")+" "+(string?)call.Body["Appointment"]!["Note"]);
						if(status!=null) {
							appointmentNow=appointmentNow.Copy();
							appointmentNow.AptStatus=Enum.Parse<ApptStatus>((string)status!);
						}
						JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointmentNow);
						rig.Kit.Api.Documents["/appointments/"+_appointment.AptNum]=(JsonObject)jsonObject.DeepClone();
						rig.Practice.Change();
						return new JsonObject { ["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),["ProcNumsScheduled"]=new JsonArray(),["ProcNumsElsewhere"]=new JsonArray(),
							["Warnings"]=new JsonArray(),["Appointment"]=jsonObject };
					},call => null!);
					List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
						Pump();
						OpenPmsDental.UI.ComboBox comboStatus=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus");
						comboStatus.SetSelectedEnum(apptStatus);
						WindowRig.Set(form,"_isBrokenMissed",true);
						rig.Kit.Api.CountAnswersToLose=isStored ? 3 : 0;//and of the retries
						Assert.IsFalse(Save(form),what);
						isFirstTried=true;
						rig.Kit.Api.CountAnswersToLose=0;
						isDown=false;
						comboStatus.SetSelectedEnum(ApptStatus.Scheduled);
						WindowRig.Get<Control>(form,"textNote").Text="Stays";
						if(!isReadable) {
							rig.Practice.CodeRefusal="forbidden";
							Assert.IsFalse(Save(form),what);
							Assert.AreEqual(0,listStored.Count,what+": nothing goes while nobody can say what became of the first");
							rig.Practice.CodeRefusal="";
						}
						Assert.IsTrue(Save(form),what);
					});
					Assert.AreEqual(isStored ? "Complete  | Scheduled Stays" : "as it is Stays",string.Join(" | ",listStored),what);
					Assert.AreEqual(ApptStatus.Scheduled,appointmentNow.AptStatus,what);
					Assert.AreEqual(isReadable ? 1 : 2,listMessages.Count,what+": "+string.Join("\n",listMessages));
				}
			});
		}

		///<summary>The completion is stored, and only its answer is lost: that its procedures are complete now is this window's own doing, and no news.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ACompletionWhoseAnswerIsLost_IsNoNews() {
			WithFutureCompletions(() => {
				using Rig rig=new Rig(isApi:true);
				bool isStored=false;
				Appointment appointmentCompleted=_appointment.Copy();
				appointmentCompleted.AptStatus=ApptStatus.Complete;
				rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isStored ? MakeWindowAfter("Attached",x => x["ProcStatus"]="C",appointmentCompleted) : MakeWindow(_appointment);
				List<string> listSent=new List<string>();
				ServeSave(rig,listSent,() => isStored=true);
				List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Pump();
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Complete);
					rig.Kit!.Api.CountAnswersToLose=3;//and of the retries
					Assert.IsFalse(Save(form));
					rig.Kit.Api.CountAnswersToLose=0;
					Assert.IsTrue(Save(form));
				});
				Assert.AreEqual("Attached",string.Join(" | ",listSent),"stored once");
				Assert.AreEqual(1,listMessages.Count,"of the lost answer alone: "+string.Join("\n",listMessages));
			});
		}

		///<summary>While the user fills in the broken procedure, a colleague takes a procedure off the visit: it is looked at once more just before the save.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatAColleagueDoes_WhileTheBrokenProcedureIsFilledIn_IsSeenBeforeTheSave() {
			using Rig rig=new Rig(isApi:true);
			bool isChanged=false;
			rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isChanged ? MakeWindowAfter("Attached",x => x["AptNum"]=null) : MakeWindow(_appointment);
			List<string> listSent=new List<string>();
			ServeSave(rig,listSent);
			AppointmentL.FuncShowBrokenOverride=x => {
				if(!isChanged) {
					isChanged=true;
					Thread.Sleep(2500);//longer than the reading at the start of the save is good for
				}
				return true;
			};
			List<string> listMessages;
			try {
				listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Pump();
					Invert(form,"Free");
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Broken);
					WindowRig.Set(form,"_isBrokenMissed",true);
					WindowRig.Set(form,"_procedureCodeBroken",new ProcedureCode { CodeNum=ProcedureCodes.GetProcCode(CODE).CodeNum,ProcCode="D9986" });
					Assert.IsFalse(Save(form));
					Assert.AreEqual(0,listSent.Count);
					Assert.IsTrue(Save(form));
				});
			}
			finally {
				AppointmentL.FuncShowBrokenOverride=null;
			}
			Assert.AreEqual("Free",listSent.Single());
			Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
			StringAssert.Contains(listMessages[0],GetLine("Attached","was taken off this appointment"));
		}

		///<summary>A save that keeps the window open (Lab, for one) takes over what a colleague put on the visit, and says nothing of it: it is told before the visit is completed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatASaveTookOverWithoutAWord_IsToldBeforeTheVisitIsCompleted() {
			WithFutureCompletions(() => {
				using Rig rig=new Rig(isApi:true);
				bool isChanged=false;
				rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isChanged ? MakeWindowAfter("Free",x => { x["AptNum"]=_appointment.AptNum;x["ProcFee"]=75; }) : MakeWindow(_appointment);
				List<string> listSent=new List<string>();
				ServeSave(rig,listSent);
				List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Pump();
					isChanged=true;
					rig.Happens("procedure.updated",_dictProcs["Free"].ProcNum);
					WaitUntil(() => WindowRig.Get<bool>(form,"_isChangedElsewhere"),"the news");
					Assert.IsTrue(Save(form,isClosing:false));
					Pump();
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Complete);
					Assert.IsFalse(Save(form));
					Assert.IsTrue(Save(form));
				});
				Assert.AreEqual("Attached,Free | Attached,Free",string.Join(" | ",listSent));
				Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
				StringAssert.Contains(listMessages[0],GetLine("Free","was put on this appointment"));
			});
		}

		///<summary>A colleague changes a fee, and no event has told it when a save keeps the window open: the answer after that save has the new fee. The save itself changes no fee, so it is told before the visit is
		///completed.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AFeeThatCameWithTheWindowsOwnSave_IsToldBeforeTheVisitIsCompleted() {
			WithFutureCompletions(() => {
				using Rig rig=new Rig(isApi:true);
				bool isChanged=false;
				rig.Practice.FuncMake=(aptNumAsked,dictQuery) => isChanged ? MakeWindowAfter("Attached",x => x["ProcFee"]=150) : MakeWindow(_appointment);
				List<string> listSent=new List<string>();
				ServeSave(rig,listSent);
				List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Pump();
					isChanged=true;
					Assert.IsTrue(Save(form,isClosing:false));
					Pump();
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Complete);
					Assert.IsFalse(Save(form));
					Assert.IsTrue(Save(form));
				});
				Assert.AreEqual("Attached | Attached",string.Join(" | ",listSent));
				Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
				StringAssert.Contains(listMessages[0],GetLine("Attached","fee 150.00 (before: 100.00)"));
			});
		}

		///<summary>The save is stored and its answer lost. What the user changes after it is what counts: a procedure that is unticked again stays off, and a note that is typed further is saved. Both took the
		///window's own first save for somebody else's.</summary>
		[TestMethod]
		public void AfterALostAnswer_TheFirstSaveGoesOnceMore_AndThenWhatWasChangedSince() {
			foreach((bool isUntickedAgain,bool isTypedFurther) in new[] { (false,false),(true,false),(false,true) }) {
				using Rig rig=new Rig(isApi:true);
				string what="unticked again: "+isUntickedAgain+", typed further: "+isTypedFurther;
				string path="/appointments/"+_appointment.AptNum;
				JsonObject stored=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),_appointment);
				rig.Kit!.Api.Documents[path]=stored;
				bool isFreeOn=false;
				rig.Practice.FuncMake=(aptNumAsked,dictQuery) => MakeWindowWith(new Dictionary<string,long?> { ["Attached"]=_appointment.AptNum,["Free"]=isFreeOn ? _appointment.AptNum : (long?)null,
					["Elsewhere"]=_appointmentOther.AptNum },(Appointment)ApiRowValues.FromJson(ApiRowTables.Get<Appointment>(),stored,"test"));
				List<string> listSent=new List<string>();
				rig.Kit.Api.Serve(ApiOperations.SaveAppointmentEdit,call => {
					List<long> listProcNums=call.Body["ProcNums"]!.AsArray().Select(x => (long)x!).ToList();
					isFreeOn=listProcNums.Contains(_dictProcs["Free"].ProcNum);
					listSent.Add(listProcNums.Count+" "+(string?)call.Body["Appointment"]!["Note"]);
					stored=(JsonObject)stored.DeepClone();
					foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body["Appointment"]!.AsObject()) {
						stored[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
					}
					rig.Kit.Api.Documents[path]=stored;
					rig.Practice.Change();
					return new JsonObject { ["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),["ProcNumsScheduled"]=new JsonArray(),["ProcNumsElsewhere"]=new JsonArray(),
						["Warnings"]=new JsonArray(),["Appointment"]=stored.DeepClone() };
				},call => null!);
				List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Pump();
					Invert(form,"Free");
					WindowRig.Get<Control>(form,"textNote").Text="A";
					rig.Kit.Api.CountAnswersToLose=3;//and of the retries
					Assert.IsFalse(Save(form),what);
					rig.Kit.Api.CountAnswersToLose=0;
					Pump(1000);//the window may read by itself meanwhile
					Assert.AreEqual(2,WindowRig.Get<GridOD>(form,"gridProc").SelectedIndices.Length,what);
					if(isUntickedAgain) {
						Invert(form,"Free");
						Pump(1000);
					}
					if(isTypedFurther) {
						WindowRig.Get<Control>(form,"textNote").Text="AB";
					}
					rig.TakeAsked();
					Assert.IsTrue(Save(form),what);
					string asked=rig.TakeAsked();
					Assert.IsTrue(asked.StartsWith("POST ",StringComparison.Ordinal),"The first save goes before anything is read: "+asked);
				});
				Assert.AreEqual("2 A"+(isUntickedAgain ? " | 1 " : isTypedFurther ? " | 2 AB" : ""),string.Join(" | ",listSent),what);
				Assert.AreEqual(1,listMessages.Count,what+", of the lost answer alone: "+string.Join("\n",listMessages));
			}
		}

		///<summary>What the window saved itself is no news: a save that leaves it open, and one of which the API can't say whether it was stored.</summary>
		[TestMethod]
		public void TheWindowsOwnSaves_AreNoNews() {
			using Rig rig=new Rig(isApi:true);
			bool isFreeOn=false;
			rig.Practice.FuncMake=(aptNumAsked,dictQuery) => MakeWindowWith(new Dictionary<string,long?> { ["Attached"]=_appointment.AptNum,["Free"]=isFreeOn ? _appointment.AptNum : (long?)null,
				["Elsewhere"]=_appointmentOther.AptNum });
			List<string> listSent=new List<string>();
			int countFailures=0;
			ServeSave(rig,listSent,() => {
				isFreeOn=listSent.Last().Contains("Free",StringComparison.Ordinal);
				if(countFailures-->0) {
					throw new FakeSetupListsApi.Refusal(409,"save_in_doubt","It may have been saved.");
				}
			});
			List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Pump();
				Invert(form,"Free");
				countFailures=1;
				Assert.IsFalse(Save(form,isClosing:false));
				Pump();
				Invert(form,"Free");//it may be stored with it
				Assert.IsTrue(Save(form,isClosing:false));
				Pump();
				Invert(form,"Free");
				Assert.IsTrue(Save(form));
			});
			Assert.AreEqual("Attached,Free | Attached | Attached,Free",string.Join(" | ",listSent));
			Assert.AreEqual(1,listMessages.Count,"of the save in doubt alone: "+string.Join("\n",listMessages));
		}
		#endregion What others do with the procedures

		///<summary>Somebody else's change moves nothing in an open window. Save asks where the appointment stands only when something was told.</summary>
		[TestMethod]
		public void AChangeElsewhere_LeavesTheWindow_AndIsLookedAtBeforeTheSave() {
			using Rig rig=new Rig(isApi:true);
			List<string> listMessages=InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				bool IsPlaceUnchanged() => (bool)typeof(FormApptEdit).GetMethod("BesideProgram_IsPlaceUnchangedElsewhere",FLAGS)!.Invoke(form,null)!;
				Pump();
				List<string> listLines=Describe(form);
				rig.TakeAsked();
				Assert.IsTrue(IsPlaceUnchanged());
				Assert.AreEqual("",rig.TakeAsked());
				rig.Happens("appointment.updated",_appointment.AptNum);
				WaitUntil(() => WindowRig.Get<bool>(form,"_isChangedElsewhere"),"the news");
				Pump();
				CollectionAssert.AreEqual(listLines,Describe(form));
				Assert.AreEqual("",rig.TakeAsked());
				string path=AppointmentsApiKit.PathOf(_appointment.AptNum);
				rig.Kit!.Api.Documents[path]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),_appointment);
				Assert.IsTrue(IsPlaceUnchanged(),"another change than of its place");
				Assert.AreEqual(path,rig.TakeAsked());
				Appointment appointmentMoved=_appointment.Copy();
				appointmentMoved.AptDateTime=_appointment.AptDateTime.AddHours(2);
				rig.Kit.Api.Documents[path]=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointmentMoved);
				Assert.IsFalse(IsPlaceUnchanged());
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
		}

		///<summary>Whether a deletion is told to another program: the window's answer says it, and the messages are looked at only when one may have gone out since.</summary>
		[TestMethod]
		public void WhetherAMessageWasSent_IsAskedForOnly_WhenOneMayHaveGoneOutSince() {
			using Rig rig=new Rig(isApi:true);
			bool isSent=true;
			rig.Practice.FuncMake=(aptNum,dictQuery) => {
				JsonObject jsonObject=MakeWindow(_appointment);
				jsonObject["IsHL7MessageSent"]=isSent;
				return jsonObject;
			};
			bool WasSent(FormApptEdit form) => (bool)typeof(FormApptEdit).GetMethod("Reads_WasHL7MessageSent",FLAGS)!.Invoke(form,null)!;
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => Assert.IsTrue(WasSent(form),"The database has none: it was not looked at."));
			isSent=false;
			HL7Msgs.Insert(new HL7Msg { AptNum=_appointment.AptNum,PatNum=_patient.PatNum,HL7Status=HL7MessageStatus.OutPending,MsgText="Synthetic" });
			try {
				InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
					Assert.IsFalse(WasSent(form),"nothing was told since the answer");
					FieldInfo fieldInfoSentHere=typeof(FormApptEdit).GetField("_isSiuSentHere",FLAGS)!;
					fieldInfoSentHere.SetValue(form,true);
					Assert.IsTrue(WasSent(form),"the window's own");
					fieldInfoSentHere.SetValue(form,false);
					rig.Happens("appointment.updated",_appointment.AptNum);
					WaitUntil(() => WindowRig.Get<bool>(form,"_isChangedElsewhere"),"the news");
					Assert.IsTrue(WasSent(form),"another computer's");
				});
			}
			finally {
				DataCore.NonQ("DELETE FROM hl7msg WHERE AptNum="+POut.Long(_appointment.AptNum));
			}
		}

		[TestMethod]
		public void ClosedWithoutSaving_NothingIsAsked() {
			using Rig rig=new Rig(isApi:true);
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Pump();
				rig.TakeAsked();
				Close(form);
				Pump();
				Assert.AreEqual("",rig.TakeAsked());
			});
		}

		///<summary>The answer has the newest; the others come a moment later, each once.</summary>
		[TestMethod]
		public void OlderCommunications_FollowInTheBackground() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.FuncMake=(aptNum,dictQuery) => {
				JsonObject jsonObject=MakeWindow(_appointment);
				jsonObject["Comms"]!.AsArray().RemoveAt(0);//Long ago
				jsonObject["HasMoreComms"]=true;
				return jsonObject;
			};
			rig.Kit!.Api.Documents["/commlogs"]=new JsonObject { ["Items"]=ScreenPractice.ToArray(_dictCommlogs.Values.Select(x => ApiRowValues.ToJson(ApiRowTables.Get<Commlog>(),x))),["Next"]=null };
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				WaitUntil(() => GetRows(form,"gridComm").Count==4,"the older ones");
				Assert.IsTrue(GetRows(form,"gridComm").Any(x => x.Contains("Long ago")));
			});
		}

		///<summary>A user who may not see it: the answer does not have it. The age is there, and nothing pretends that there is no birth date.</summary>
		[TestMethod]
		public void ABirthDateThatIsLeftOut_IsDrawnMasked() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.FuncMake=(aptNum,dictQuery) => {
				JsonObject jsonObject=MakeWindow(_appointment);
				jsonObject["Patient"]!.AsObject().Remove("Birthdate");
				return jsonObject;
			};
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Assert.AreEqual("Birthdate|"+Patients.GetBirthdateMask(),GetRows(form,"gridPatient").Single(x => x.StartsWith("Birthdate|")));
				Assert.IsFalse(Describe(form).Any(x => x.Contains("1985")));
			});
		}
		#endregion An open window

		#region Faults, in the database's way to read
		///<summary>B1: at opening by the schedule's rule (100, less 20 of discount, less 30 of insurance), after a click by another, without the discount.</summary>
		[TestMethod]
		public void EstPatientPortion_HasOneRule_AtOpeningAndAfterAClick() {
			using Rig rig=new Rig(isApi:false);
			InWindow(() => new FormApptEdit(_appointment.AptNum),form => {
				Assert.AreEqual("50.00",GetPortion(form));
				WindowRig.Call(form,"CalcEstPatientPortion");
				Assert.AreEqual("50.00",GetPortion(form));
				WindowRig.Get<GridOD>(form,"gridProc").SetAll(true);
				WindowRig.Call(form,"CalcEstPatientPortion");
				Assert.AreEqual("170.00",GetPortion(form));
			});
		}

		///<summary>B2.</summary>
		[TestMethod]
		public void ACustomFieldWithTwoValues_HasTheFirst() {
			using Rig rig=new Rig(isApi:false);
			DataTable table=Appointments.GetApptFields(_appointment.AptNum);
			DataRow dataRow=table.Rows.Cast<DataRow>().Single(x => x["FieldName"].ToString()==FIELD);
			Assert.AreEqual("A2",dataRow["FieldValue"].ToString());
			Assert.AreEqual(_listApptFields[0].ApptFieldNum.ToString(),dataRow["ApptFieldNum"].ToString());
		}

		///<summary>B3: sorted by the day alone, the e-mail stood after both log entries.</summary>
		[TestMethod]
		public void CommunicationsOfOneDay_AreInTheOrderOfTheirTime() {
			using Rig rig=new Rig(isApi:false);
			DataTable table=Appointments.GetCommTable(_patient.PatNum.ToString(),_appointment.AptNum);
			CollectionAssert.AreEqual(new[] { "Long ago","In the morning","At eleven","In the afternoon" },table.Rows.Cast<DataRow>().Select(x => x["Note"].ToString()+x["Subject"]).ToArray());
		}

		///<summary>D2 and D3: the plans are read before the history and the check that need them, so that none is read alone.</summary>
		[TestMethod]
		public void Opening_ReadsNoPlanAlone() {
			using Rig rig=new Rig(isApi:false);
			HashSet<DbQueryObj> hashSetQueries=new HashSet<DbQueryObj>();//the monitor fires at the start and the end, with the same object
			ODEventHandler odEventHandler=e => {
				if(e.Tag is DbQueryObj dbQueryObj && dbQueryObj.Command!=null && dbQueryObj.Command.Contains("FROM insplan WHERE plannum = '")) {
					lock(hashSetQueries) {
						hashSetQueries.Add(dbQueryObj);
					}
				}
			};
			InWindow(() => {
				QueryMonitor.Monitor.IsMonitoring=true;
				QueryMonitor.Monitor.Fired+=odEventHandler;
				return new FormApptEdit(_appointment.AptNum);
			},form => {
				QueryMonitor.Monitor.Fired-=odEventHandler;
				QueryMonitor.Monitor.IsMonitoring=false;
			});
			Assert.AreEqual(0,hashSetQueries.Count,string.Join("\n",hashSetQueries.Select(x => x.Command)));
		}
		#endregion Faults, in the database's way to read
	}
}
