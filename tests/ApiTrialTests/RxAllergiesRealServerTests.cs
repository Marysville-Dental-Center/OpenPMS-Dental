// RX-ALLERGIES (docs/specs/rx-allergies.md): Edit Rx against the trial's real OpenPMS API: which questions about the patient's allergies staff are shown, and what is stored and printed after each answer.
// Synthetic data only. Nothing goes to a printer: a debug build shows its preview, which is closed here before it draws.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using UnitTestsCore;

namespace ApiTrialTests {
	///<summary>Runs when OPMS_TRIAL_RX_ALLERGIES is 1, and then alone in its process: it connects the program itself. Its one patient stays; the allergies and prescriptions are deleted again.</summary>
	[TestClass]
	public class RxAllergiesRealServerTests {
		private const string PENICILLIN="Penicillin";
		private const string AMOXICILLIN="Amoxicillin";
		private const string RELATED_AMOXICILLIN="Amoxicillin 500 mg: this patient is allergic to Penicillin (Rash), and amoxicillin is a penicillin. Prescribe it anyway?";
		private static RequestRecorder? _requestRecorder;
		private static AnswerLoser _answerLoser=null!;
		private static Patient _patient=null!;
		private static readonly List<long> _listAllergyDefNumsMade=new List<long>();
		///<summary>What was shown since the last TakeShown, each message box as "caption: text -> answer".</summary>
		private readonly List<string> _listShown=new List<string>();
		private DialogResult _answer=DialogResult.No;

		///<summary>While it is on, a new prescription is stored, and its answer doesn't arrive.</summary>
		private sealed class AnswerLoser:DelegatingHandler {
			public volatile bool IsOn;
			///<summary>The Idempotency-Key of each new prescription that was accepted, and whether the API said that it had been sent before.</summary>
			public readonly List<(string key,bool isReplayed)> ListAccepted=new List<(string,bool)>();

			public AnswerLoser(HttpMessageHandler httpMessageHandler):base(httpMessageHandler) {
			}

			private HttpResponseMessage Take(HttpRequestMessage httpRequestMessage,HttpResponseMessage httpResponseMessage) {
				if(httpRequestMessage.Method!=HttpMethod.Post || !httpRequestMessage.RequestUri!.AbsolutePath.EndsWith("/rxpats",StringComparison.Ordinal) || !httpResponseMessage.IsSuccessStatusCode) {
					return httpResponseMessage;
				}
				ListAccepted.Add((string.Join("",httpRequestMessage.Headers.GetValues("Idempotency-Key")),httpResponseMessage.Headers.Contains("Idempotent-Replayed")));
				if(!IsOn) {
					return httpResponseMessage;
				}
				httpResponseMessage.Dispose();
				throw new HttpRequestException(HttpRequestError.ResponseEnded,"The answer is lost.");
			}

			protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				return Take(httpRequestMessage,base.Send(httpRequestMessage,cancellationToken));
			}

			protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				return Take(httpRequestMessage,await base.SendAsync(httpRequestMessage,cancellationToken).ConfigureAwait(false));
			}
		}

		#region Before and after
		private static void Connect() {
			if(_requestRecorder!=null) {
				return;
			}
			TrialSettings trialSettings=TrialSettings.ReadFromVariable()!;
			TrialDatabaseAddress address=trialSettings.DatabaseRouted;
			TrialGuard.CheckDatabase(address);
			TrialCulture.Set();
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			new DataConnection().SetDb(address.Host+":"+address.Port.ToString(CultureInfo.InvariantCulture),address.Name,address.User,address.Password,"","",DatabaseType.MySql,true,
				address.Port==DevDbTls.PORT ? DevDbTls.GetSslCa(address.Host) : "");
			Security.CurComputerName="RX-ALLERGIES-TRIAL";
			RequestRecorder requestRecorder=RoutedConnection.Connect(trialSettings,ApiRouting.AreasOfRelease.Where(x => x!=ApiArea.Email).ToArray());
			//The same connection, with what loses an answer in front
			_answerLoser=new AnswerLoser(requestRecorder);
			HttpClient httpClient=new HttpClient(_answerLoser) { BaseAddress=trialSettings.Address.BaseUri,Timeout=Timeout.InfiniteTimeSpan };
			httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OpenPmsDental");
			ApiConnection.TransportOverride=new ApiTransport(trialSettings.Address,httpClient,null,Console.Error.WriteLine,true,TimeProvider.System,ApiConnection.FailFast);
			Userod userod=null!;
			RoutedConnection.Arrange(() => userod=Userods.GetUserByName(TrialUser.Administrator,false));
			Security.CurUser=userod;
			Clinics.SetClinicNum(0);
			ApiConnection.NoteSignIn(userod,ApiAuthMethod.Password);
			ApiConnection.GetSession();
			SystemCapabilities systemCapabilities=ApiConnection.GetCapabilitiesOpening()!;
			Console.WriteLine("Server: "+systemCapabilities.Implementation+" "+systemCapabilities.Version+", API "+systemCapabilities.ApiVersion);
			RoutedConnection.Arrange(() => {
				long patNum=PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX(PatNum),0) FROM patient WHERE LName='Sample' AND FName='Rxallergies'"));
				_patient=patNum>0 ? Patients.GetPat(patNum) : PatientT.CreatePatient(lName:"Sample",fName:"Rxallergies",priProvNum:Providers.GetFirst(true).ProvNum);
			});
			Console.WriteLine("Patient "+_patient.PatNum);
			_requestRecorder=requestRecorder;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(Environment.GetEnvironmentVariable("OPMS_TRIAL_RX_ALLERGIES")!="1") {
				Assert.Inconclusive("API trial, a prescription and the allergies: NOT RUN. OPMS_TRIAL_RX_ALLERGIES is not 1.");
			}
			Assert.IsTrue(ODBuild.IsDebug(),"Only a debug build shows its preview in place of printing.");
			Connect();
			DeleteRows();
			Assert.IsTrue(PrescriptionSaves.IsAllergyAsked(),"The server doesn't ask about allergies.");
			_requestRecorder!.Clear();
			_answerLoser.ListAccepted.Clear();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_requestRecorder==null) {
				return;
			}
			_answerLoser.IsOn=false;
			ApiConnection.FailFast.NoteSuccess();
			DeleteRows();
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_requestRecorder==null) {
				return;
			}
			_listAllergyDefNumsMade.ForEach(AllergyDefs.Delete);
			ApiConnection.EndSession();
		}

		private static void DeleteRows() {
			GetStored().ForEach(x => RxPats.Delete(x.rxNum));
			foreach(Allergy allergy in Allergies.GetAll(_patient.PatNum,showInactive:true)) {
				Allergies.Delete(allergy.AllergyNum);
			}
			Assert.AreEqual(0,GetStored().Count);
		}

		private static void AddAllergy(string name) {
			AllergyDef? allergyDef=AllergyDefs.GetAll(includeHidden:false).Find(x => x.Description==name);
			if(allergyDef==null) {
				allergyDef=new AllergyDef { Description=name };
				allergyDef.AllergyDefNum=AllergyDefs.Insert(allergyDef);
				_listAllergyDefNumsMade.Add(allergyDef.AllergyDefNum);
				Console.WriteLine("Made in the list of allergies: "+name);
			}
			Allergies.Insert(new Allergy { PatNum=_patient.PatNum,AllergyDefNum=allergyDef.AllergyDefNum,Reaction="Rash",StatusIsActive=true });
		}

		///<summary>From the database itself.</summary>
		private static List<(long rxNum,string text)> GetStored() {
			DataTable table=new DataTable();
			RoutedConnection.Arrange(() => table=DataCore.GetTable("SELECT RxNum,Drug,Sig,SendStatus FROM rxpat WHERE PatNum="+POut.Long(_patient.PatNum)+" ORDER BY RxNum"));
			return table.Rows.Cast<DataRow>().Select(x => (PIn.Long(x["RxNum"].ToString()),x["Drug"]+" | "+x["Sig"]+" | "+(RxSendStatus)PIn.Int(x["SendStatus"].ToString()))).ToList();
		}

		private static void AssertStored(params string[] arrayExpected) {
			string stored=string.Join("; ",GetStored().Select(x => x.text));
			Console.WriteLine("  stored: "+(stored=="" ? "nothing" : stored));
			Assert.AreEqual(string.Join("; ",arrayExpected),stored);
		}
		#endregion Before and after

		#region The window
		///<summary>Runs what staff do, on a window's thread. A question gets _answer; the preview counts as printed.</summary>
		private void Run(Action action) {
			WindowRig.Run(action,form => {
				if(form is FormUiMessageBox formUiMessageBox) {
					DialogResult[] arrayResults=UiMessageBoxLayout.GetButtonResults(formUiMessageBox.Request.Buttons);
					DialogResult answer=arrayResults.Contains(_answer) ? _answer : arrayResults[0];
					_listShown.Add(formUiMessageBox.Request.Caption+": "+formUiMessageBox.Request.Text+" -> "+answer);
					formUiMessageBox.BeginInvoke(new Action(() => formUiMessageBox.Buttons[Array.IndexOf(arrayResults,answer)].PerformClick()));
					return true;
				}
				_listShown.Add("window "+form.GetType().Name);
				if(form is FormPrintPreview) {
					form.DialogResult=DialogResult.OK;
				}
				return form is FormPrintPreview;
			});
		}

		private static void WaitUntil(Func<bool> func,string what) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(60);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Not there after a minute: "+what);
				Application.DoEvents();
				Thread.Sleep(10);
			}
		}

		///<summary>Edit Rx as the Chart opens it. rxNum 0: a new one, from the button Blank.</summary>
		private static FormRxEdit Open(long rxNum=0) {
			RxPat rxPat=rxNum>0 ? FormRxEdit.GetToOpen(rxNum,_patient.PatNum)! : new RxPat { PatNum=_patient.PatNum,RxDate=DateTime.Today,ClinicNum=_patient.ClinicNum,SendStatus=RxSendStatus.Unsent };
			FormRxEdit formRxEdit=new FormRxEdit(_patient,rxPat) { IsNew=rxNum==0,ShowInTaskbar=false,Opacity=0 };
			formRxEdit.Show();
			WaitUntil(() => WindowRig.Get<OpenPmsDental.UI.ComboBox>(formRxEdit,"comboSendStatus").Items.Count>0 && (rxNum==0 || WindowRig.Get<Control>(formRxEdit,"textDrug").Text!=""),"the prescription");
			WaitUntil(() => !WindowRig.Get<Control>(formRxEdit,"textAllergies").Text.StartsWith("Loading",StringComparison.Ordinal),"the allergies");
			return formRxEdit;
		}

		private static void Type(FormRxEdit formRxEdit,string drug,string sig="One every 8 hours") {
			WindowRig.Get<Control>(formRxEdit,"textDrug").Text=drug;
			WindowRig.Get<Control>(formRxEdit,"textSig").Text=sig;
		}

		///<summary>Presses the button and looks at all that was shown. arrayExpected: the questions' texts and the windows.</summary>
		private void Press(FormRxEdit formRxEdit,string button,DialogResult answer,DialogResult closedWith,params string[] arrayExpected) {
			_answer=answer;
			_listShown.Clear();
			formRxEdit.DialogResult=DialogResult.None;
			_requestRecorder!.Clear();
			WindowRig.Call(formRxEdit,button);
			Console.WriteLine(button+", "+arrayExpected.Length+" expected, "+_listShown.Count+" shown"+string.Concat(_listShown.Select(x => "\r\n    "+x))
				+"\r\n  sent: "+string.Join("; ",_requestRecorder.GetRequests().Select(x => string.Join(" ",x.Split(' ').Take(2))))+"\r\n  window: "+formRxEdit.DialogResult);
			CollectionAssert.AreEqual(arrayExpected.Select(x => x.StartsWith("window ",StringComparison.Ordinal) ? x : "Prescription: "+x+" -> "+answer).ToArray(),_listShown,string.Join(" | ",_listShown));
			Assert.AreEqual(closedWith,formRxEdit.DialogResult);
		}
		#endregion The window

		[TestMethod]
		[DataRow("Penicillin VK 500 mg","Penicillin VK 500 mg: this patient is allergic to Penicillin (Rash). Prescribe it anyway?")]
		[DataRow("Amoxicillin 500 mg",RELATED_AMOXICILLIN)]
		[DataRow("Cephalexin 500 mg","Cephalexin 500 mg: this patient is allergic to Penicillin (Rash), and some people who are allergic to penicillin also react to cephalexin. Prescribe it anyway?")]
		[DataRow("Keflex 500 mg","Keflex 500 mg: this patient is allergic to Penicillin (Rash), and some people who are allergic to penicillin also react to cephalexin. Prescribe it anyway?")]
		public void Save_IsAskedAboutOnce_AndNoSavesNothing(string drug,string question) {
			AddAllergy(PENICILLIN);
			Run(() => {
				using(FormRxEdit formRxEdit=Open()) {
					Type(formRxEdit,drug);
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.None,question);
					AssertStored();
					Press(formRxEdit,"butSave_Click",DialogResult.Yes,DialogResult.OK,question);
					AssertStored(drug+" | One every 8 hours | Unsent");
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
				}
				using(FormRxEdit formRxEdit=Open(GetStored().Single().rxNum)) {
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
					WindowRig.Get<Control>(formRxEdit,"textSig").Text="One every 6 hours";
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
					AssertStored(drug+" | One every 6 hours | Unsent");
				}
			});
		}

		[TestMethod]
		public void Save_AnotherDrugInAStoredOne_NoLeavesItAsItWas() {
			AddAllergy(PENICILLIN);
			Run(() => {
				using(FormRxEdit formRxEdit=Open()) {
					Type(formRxEdit,"Chlorhexidine 0.12% rinse");
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
				}
				using(FormRxEdit formRxEdit=Open(GetStored().Single().rxNum)) {
					Type(formRxEdit,"Amoxicillin 500 mg");
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.None,RELATED_AMOXICILLIN);
					AssertStored("Chlorhexidine 0.12% rinse | One every 8 hours | Unsent");
					Press(formRxEdit,"butSave_Click",DialogResult.Yes,DialogResult.OK,RELATED_AMOXICILLIN);
					AssertStored("Amoxicillin 500 mg | One every 8 hours | Unsent");
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
				}
			});
		}

		///<summary>The allergy was entered after the prescription.</summary>
		[TestMethod]
		public void Print_AnOldOne_IsAskedAboutOnce_AndNoPrintsNothing() {
			Run(() => {
				using(FormRxEdit formRxEdit=Open()) {
					Type(formRxEdit,"Amoxicillin 500 mg");
					Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
				}
				AddAllergy(PENICILLIN);
				using(FormRxEdit formRxEdit=Open(GetStored().Single().rxNum)) {
					Press(formRxEdit,"butPrint_Click",DialogResult.No,DialogResult.None,RELATED_AMOXICILLIN);
					AssertStored("Amoxicillin 500 mg | One every 8 hours | Unsent");
					Press(formRxEdit,"butPrint_Click",DialogResult.Yes,DialogResult.OK,RELATED_AMOXICILLIN,"window FormPrintPreview");
					AssertStored("Amoxicillin 500 mg | One every 8 hours | Printed");
				}
				using(FormRxEdit formRxEdit=Open(GetStored().Single().rxNum)) {//as on another computer: the API has kept the Yes
					Press(formRxEdit,"butPrint_Click",DialogResult.No,DialogResult.OK,"window FormPrintPreview");
				}
			});
		}

		///<summary>Saved and printed by one click: the save asks, and the print not again.</summary>
		[TestMethod]
		public void Print_ANewOne_IsAskedAboutOnce() {
			AddAllergy(PENICILLIN);
			Run(() => {
				using FormRxEdit formRxEdit=Open();
				Type(formRxEdit,"Amoxicillin 500 mg");
				Press(formRxEdit,"butPrint_Click",DialogResult.No,DialogResult.None,RELATED_AMOXICILLIN);
				AssertStored();
				Press(formRxEdit,"butPrint_Click",DialogResult.Yes,DialogResult.OK,RELATED_AMOXICILLIN,"window FormPrintPreview");
				AssertStored("Amoxicillin 500 mg | One every 8 hours | Printed");
			});
		}

		[TestMethod]
		public void TwoAllergies_AreOneQuestion() {
			AddAllergy(PENICILLIN);
			AddAllergy(AMOXICILLIN);
			const string QUESTION="Amoxicillin 500 mg: this patient is allergic to Amoxicillin (Rash). This patient is also allergic to Penicillin (Rash), and amoxicillin is a penicillin. Prescribe it anyway?";
			Run(() => {
				using FormRxEdit formRxEdit=Open();
				Type(formRxEdit,"Amoxicillin 500 mg");
				Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.None,QUESTION);
				AssertStored();
				Press(formRxEdit,"butSave_Click",DialogResult.Yes,DialogResult.OK,QUESTION);
				AssertStored("Amoxicillin 500 mg | One every 8 hours | Unsent");
			});
		}

		[TestMethod]
		public void AnUnrelatedDrug_IsNotAskedAbout() {
			AddAllergy(PENICILLIN);
			Run(() => {
				using FormRxEdit formRxEdit=Open();
				Type(formRxEdit,"Chlorhexidine 0.12% rinse");
				Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
				AssertStored("Chlorhexidine 0.12% rinse | One every 8 hours | Unsent");
			});
		}

		///<summary>The prescription is stored, and the window doesn't know it: Save pressed again sends the same request with its key.</summary>
		[TestMethod]
		public void TheAnswerToAYesIsLost_SaveAgain_AsksAndAddsNothingTwice() {
			AddAllergy(PENICILLIN);
			Run(() => {
				using FormRxEdit formRxEdit=Open();
				Type(formRxEdit,"Amoxicillin 500 mg");
				_answerLoser.IsOn=true;
				_answer=DialogResult.Yes;
				WindowRig.Call(formRxEdit,"butSave_Click");
				_answerLoser.IsOn=false;
				Console.WriteLine("The answer is lost, shown:"+string.Concat(_listShown.Select(x => "\r\n    "+x))+"\r\n  window: "+formRxEdit.DialogResult);
				Assert.AreEqual(1,_listShown.Count(x => x.Contains("allergic")),string.Join(" | ",_listShown));
				Assert.AreEqual(2,_listShown.Count,"The question, and that there was no answer.");
				Assert.AreEqual(DialogResult.None,formRxEdit.DialogResult);
				AssertStored("Amoxicillin 500 mg | One every 8 hours | Unsent");
				Press(formRxEdit,"butSave_Click",DialogResult.No,DialogResult.OK);
				AssertStored("Amoxicillin 500 mg | One every 8 hours | Unsent");
				Console.WriteLine("Accepted: "+_answerLoser.ListAccepted.Count+", said to be repeated: "+string.Join(", ",_answerLoser.ListAccepted.Select(x => x.isReplayed)));
				Assert.AreEqual(1,_answerLoser.ListAccepted.Select(x => x.key).Distinct().Count());
			});
		}
	}
}
