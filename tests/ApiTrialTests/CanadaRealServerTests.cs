// Claims to Canada's networks with the trial's real OpenPMS API, as the windows use its answers (docs/specs/canada-claims-program.md): the setup is saved and read back, a claim goes as a file with the software number that
// was typed, without a number it is refused, Insurance Claims lists the message with its text, and a carrier's answer is read in, at once and late. The CDA's service is a stand-in that reads and writes files in a folder of
// this test: no network is called. Synthetic data only, and only what is made here is deleted again.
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
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using BCLAIMTests;
using BPROCTests;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;
using Clearinghouse=OpenPmsDentalBusiness.Clearinghouse;
using Etrans=OpenPmsDentalBusiness.Etrans;
using EtransMessageText=OpenPmsDentalBusiness.EtransMessageText;
using Userod=OpenPmsDentalBusiness.Userod;

namespace ApiTrialTests {
	///<summary>AgainstTheRealServer runs when OPMS_API_TRIAL names the kit's settings file and OPMS_TRIAL_CANADA a folder for its report, and then alone in its process: it connects the program itself.</summary>
	[TestClass]
	public class CanadaRealServerTests {
		public const string VARIABLE_FOLDER="OPMS_TRIAL_CANADA";
		private const string NUMBER_TYPED="Q7r";
		private bool _isReal;
		///<summary>Stand-ins: the claims are the API's only while a claim is sent; the windows read the database.</summary>
		private bool _isSending;
		private readonly List<string> _listReport=new List<string>();
		private CanadaKit _kit=null!;
		private long _clearinghouseNum;

		private sealed class MessageSeen {
			public string Row="";
			public string Number="";
			public string Text="";
			public string Answer="";
		}

		#region The two ways
		[TestMethod]
		[Timeout(600000)]
		public void AgainstTheRealServer() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="" || string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE))) {
				Assert.Inconclusive("API trial, claims to Canada: NOT RUN. It needs "+TrialSettings.VARIABLE_FILE+" and "+VARIABLE_FOLDER+", a folder for its report.");
			}
			Directory.CreateDirectory(folder);
			_isReal=true;
			string? region=null;
			Dictionary<string,string>? dictSettings=null;
			try {
				Connect();
				SystemCapabilities systemCapabilities=ApiConnection.GetCapabilitiesOpening()!;
				Say("Server: "+systemCapabilities.Implementation+" "+systemCapabilities.Version+", API "+systemCapabilities.ApiVersion+"; program "+typeof(Claim).Assembly.GetName().Version);
				//As the program decides it at a practice: by the two rows that its steps write, and by what this server lists.
				Assert.AreEqual(ClaimsAreaOwner.Api,ClaimsLegacySetting.GetOwnerFromValues("0","1"));
				Assert.IsTrue(ApiClaims.IsClaimsAreaServed(true,ApiConnection.GetCapabilitiesOpening,ApiConnection.GetCapabilities,ApiConnection.FailFast,""),"The server doesn't serve the claims.");
				Assert.IsTrue(ApiClaims.IsCanadaServed(),"The server doesn't list ClaimsCanada: its own setting for claims to Canada has to be on.");
				RoutedConnection.Arrange(() => {
					dictSettings=ReadSettings();
					SaveSettings(new Dictionary<string,string> { [ClaimsLegacySetting.KEY_LEGACY]="0",[ClaimsLegacySetting.KEY_SENDING_ONLY]="1" });
				});
				Say("Whose the claims are, before: "+string.Join(", ",dictSettings!.Select(x => x.Key+"="+x.Value))+"; now as at a new practice, off. To Canada's networks the program sends either way.");
				region=PrefC.GetString(PrefName.LanguageAndRegion);
				SetRegion("en-CA");
				Assert.AreEqual("en-CA",PrefC.GetString(PrefName.LanguageAndRegion),"The practice's region was not saved.");
				Work();
			}
			catch(Exception ex) {
				Say("FAILED: "+ex);
				throw;
			}
			finally {
				try {
					if(region!=null) {
						SetRegion(region);
					}
					if(dictSettings!=null) {
						RoutedConnection.Arrange(() => SaveSettings(dictSettings));
					}
				}
				finally {
					File.WriteAllLines(Path.Combine(folder,"canada.txt"),_listReport);
				}
			}
		}

		///<summary>The same steps with a stand-in for the OpenPMS API too, on a scratch database: that this class itself works.</summary>
		[TestMethod]
		[Timeout(600000)]
		public void WithStandIns() {
			BClaimDb.AssemblyInitialize(null!);
			Action actionEnd=() => { };
			try {
				BClaimDb.Begin();
				actionEnd=CanadaKit.UseStandInApi();
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				Work();
			}
			finally {
				actionEnd();
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
				if(Directory.Exists(folder)) {
					File.WriteAllLines(Path.Combine(folder,"canada-stand-ins.txt"),_listReport);
				}
				BClaimDb.AssemblyCleanup();
			}
		}

		private static void Connect() {
			Environment.SetEnvironmentVariable(RoutedConnection.VARIABLE_READS_ON,"1");//as the program does: every window reads through the API
			TrialSettings trialSettings=TrialSettings.ReadFromVariable()!;
			TrialDatabaseAddress address=trialSettings.DatabaseRouted;
			TrialGuard.CheckDatabase(address);
			TrialCulture.Set();
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			new DataConnection().SetDb(address.Host+":"+address.Port.ToString(CultureInfo.InvariantCulture),address.Name,address.User,address.Password,"","",DatabaseType.MySql,true,
				address.Port==DevDbTls.PORT ? DevDbTls.GetSslCa(address.Host) : "");
			Security.CurComputerName="CANADA-TRIAL";
			RoutedConnection.Connect(trialSettings,ApiRouting.AreasOfRelease.Where(x => x!=ApiArea.Email).Append(ApiArea.Claims).ToArray());//whose the claims are is a setting of its own (ClaimsLegacySetting)
			Userod userod=null!;
			RoutedConnection.Arrange(() => userod=Userods.GetUserByName(TrialUser.Administrator,false));
			Security.CurUser=userod;
			Clinics.SetClinicNum(0);
			ApiConnection.NoteSignIn(userod,ApiAuthMethod.Password);
			ApiConnection.GetSession();
			RoutedConnection.ReadListsAgain();
		}

		private static Dictionary<string,string> ReadSettings() {
			return DataCore.GetTable("SELECT SettingKey,SettingValue FROM forksetting WHERE SettingKey IN('"+ClaimsLegacySetting.KEY_LEGACY+"','"+ClaimsLegacySetting.KEY_SENDING_ONLY+"')").Rows.Cast<DataRow>()
				.ToDictionary(x => x["SettingKey"].ToString()!,x => x["SettingValue"].ToString()!);
		}

		///<summary>These two rows, and no other value of them.</summary>
		private static void SaveSettings(Dictionary<string,string> dictSettings) {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey IN('"+ClaimsLegacySetting.KEY_LEGACY+"','"+ClaimsLegacySetting.KEY_SENDING_ONLY+"')");
			foreach(KeyValuePair<string,string> keyValuePair in dictSettings) {
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES('"+keyValuePair.Key+"','"+POut.String(keyValuePair.Value)+"')");
			}
		}

		private static void SetRegion(string region) {
			Prefs.UpdateString(PrefName.LanguageAndRegion,region);//through the API, as Preferences saves it
			RoutedConnection.ReadListsAgain();
		}

		///<summary>What is there before: straight into the database.</summary>
		private void Arrange(Action action) {
			if(_isReal) {
				RoutedConnection.Arrange(action);
				return;
			}
			action();
		}

		///<summary>The lists in memory are asked for again.</summary>
		private void ReadLists() {
			if(_isReal) {
				RoutedConnection.ReadListsAgain();
				return;
			}
			Clearinghouses.RefreshCache();
		}

		private void Say(string text) => _listReport.Add(text);
		#endregion The two ways

		#region The windows
		private static void WaitUntil(Func<bool> funcIsDone,string what) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!funcIsDone()) {
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(60),"It did not come: "+what);
				Application.DoEvents();
				Thread.Sleep(10);
			}
		}

		///<summary>Runs the action on a thread for windows, in Canada. funcWork: what is done in a window that opens over the first one, null for one that is only closed. Returns what the message boxes said.</summary>
		private static List<string> InWindows(Action action,Func<Form,Action?> funcWork) {
			ExceptionDispatchInfo? exceptionDispatchInfo=null;
			List<string> listMessages=WindowRig.Run(() => {
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-CA");
				action();
			},form => {
				Action? actionWork=funcWork(form);
				if(actionWork==null) {
					return false;
				}
				form.BeginInvoke((Action)(() => {
					try {
						actionWork();
					}
					catch(Exception ex) {
						exceptionDispatchInfo??=ExceptionDispatchInfo.Capture(ex is System.Reflection.TargetInvocationException && ex.InnerException!=null ? ex.InnerException : ex);
					}
					finally {
						if(!form.IsDisposed && form.Visible) {
							form.Close();
						}
					}
				}));
				return true;
			});
			exceptionDispatchInfo?.Throw();
			return listMessages;
		}

		///<summary>Edit Clearinghouse: the connection, the folder and the software number are typed and saved.</summary>
		private List<string> SaveSetup(string number) {
			List<string> listMessages=InWindows(() => Assert.IsTrue(FormClearinghouses.ShowEditForHq(_clearinghouseNum,0),"The clearinghouse is not there."),form => {
				if(!(form is FormClearinghouseEdit)) {
					return null;
				}
				return () => {
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboCommBridge").SetSelectedEnum(EclaimsCommBridge.ITRANS2);
					WindowRig.Call(form,"comboCommBridge_SelectionChangeCommitted");
					WindowRig.Get<Control>(form,"textExportPath").Text=_kit.Kit.ExportPath;
					WindowRig.Get<Control>(form,"_textSoftwareNumber").Text=number;
					WindowRig.Call(form,"butSave_Click");
				};
			});
			ReadLists();
			return listMessages;
		}

		///<summary>What Edit Clearinghouse shows when it is opened again.</summary>
		private string ReadSetup() {
			string shown="";
			InWindows(() => Assert.IsTrue(FormClearinghouses.ShowEditForHq(_clearinghouseNum,0)),form => {
				if(!(form is FormClearinghouseEdit)) {
					return null;
				}
				return () => shown=string.Join("|",WindowRig.Get<Control>(form,"_textSoftwareNumber").Text,WindowRig.Get<Control>(form,"textExportPath").Text,
					WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboCommBridge").GetSelected<EclaimsCommBridge>(),WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboFormat").GetSelected<ElectronicClaimFormat>());
			});
			return shown;
		}

		///<summary>Insurance Claims: the claim's newest message in the history, and Edit Transaction opened on it. Null when the history doesn't have the claim.</summary>
		private static MessageSeen? ReadMessage(long claimNum) {
			MessageSeen? messageSeen=null;
			InWindows(() => {
				using FormClaimsSend formClaimsSend=new FormClaimsSend { ShowInTaskbar=false,StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0) };
				formClaimsSend.Show();
				object? apiScreen=WindowRig.Get<object?>(formClaimsSend,"_apiScreenHistory");
				if(apiScreen!=null) {
					WaitUntil(() => apiScreen.GetType().GetProperty("State")!.GetValue(apiScreen)!.ToString()=="Shown","the history of Insurance Claims");
				}
				Stopwatch stopwatch=Stopwatch.StartNew();
				WaitUntil(() => stopwatch.ElapsedMilliseconds>500,"");//what came is drawn
				DataTable table=WindowRig.Get<DataTable>(formClaimsSend,"_tableHistory");
				GridOD gridHistory=WindowRig.Get<GridOD>(formClaimsSend,"gridHistory");
				Assert.AreEqual(table.Rows.Count,gridHistory.ListGridRows.Count);
				int row=table.Rows.Cast<DataRow>().ToList().FindLastIndex(x => x["ClaimNum"].ToString()==claimNum.ToString(CultureInfo.InvariantCulture));
				if(row<0) {
					return;
				}
				messageSeen=new MessageSeen { Row=string.Join(" | ",gridHistory.ListGridRows[row].Cells.Select(x => x.Text)),Number=table.Rows[row]["OfficeSequenceNumber"].ToString()! };
				WindowRig.CallWith(formClaimsSend,"gridHistory_CellDoubleClick",new ODGridClickEventArgs(0,row,MouseButtons.Left));
			},form => {
				if(!(form is FormEtransEdit)) {
					return null;
				}
				return () => {
					string GetText(string box) => WindowRig.Get<Control>(form,box).Text;
					WaitUntil(() => GetText("textDateTimeTrans")!="" && !GetText("textMessageText").StartsWith("Loading",StringComparison.Ordinal) && !GetText("textAckMessage").StartsWith("Loading",StringComparison.Ordinal),
						"the message in Edit Transaction");
					messageSeen!.Text=GetText("textMessageText");
					messageSeen.Answer=GetText("textAckMessage");
				};
			});
			return messageSeen;
		}
		#endregion The windows

		#region The steps
		///<summary>It Did Not Go Out, as in Edit Claim and Insurance Claims, and Yes to its question. What was said.</summary>
		private List<string> SettleNotSent(Claim claim) {
			bool isSettled=false;
			_isSending=true;
			try {
				Assert.IsTrue(LegacyOpenSends.IsUsed(),"The windows don't show that the claim may have gone, and staff can't settle it.");
				List<string> listMessages=InWindows(() => isSettled=LegacySendL.Settle(new List<long> { claim.ClaimNum },isSent:false),form => {
					if(!(form is CodeBase.FormUiMessageBox)) {
						return null;
					}
					return () => GetControls(form).OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text=="&Yes")?.PerformClick();
				});
				Assert.IsTrue(isSettled,string.Join(" / ",listMessages));
				Assert.IsFalse(LegacyOpenSends.Read(isBackground:false).ContainsKey(claim.ClaimNum),"Still open.");
				return listMessages;
			}
			finally {
				_isSending=false;
			}
		}

		private static IEnumerable<Control> GetControls(Control control) => control.Controls.Cast<Control>().SelectMany(x => GetControls(x).Prepend(x));

		///<summary>As Edit Claim sends it. The texts are what staff read.</summary>
		private CanadianSendResult Send(Claim claim,out string shown) {
			List<string> listShown=new List<string>();
			_isSending=true;
			try {
				Clearinghouse clearinghouse=Clearinghouses.OverrideFields(Clearinghouses.GetClearinghouse(_clearinghouseNum),0);
				return CanadianSender.Send(clearinghouse,Claims.GetQueueList(claim.ClaimNum,0,0).Single(),new ClaimLaunchReport { Context=LegacySendContext.EditClaim },listShown.Add);
			}
			finally {
				_isSending=false;
				shown=string.Join(" / ",listShown);
				Say("Claim "+claim.ClaimNum+" sent; staff read: ["+shown+"]");
			}
		}

		private static string WithoutBlanks(string text) => new string(text.Where(x => !char.IsWhiteSpace(x)).ToArray());

		///<summary>The stand-in for the API writes nothing, so its transaction is made by hand, for the windows.</summary>
		private void MakeTransaction(Claim claim,CanadaScenario scenario,string message,string answer) {
			if(_isReal) {
				return;
			}
			long ackEtransNum=Etranss.Insert(new Etrans { PatNum=claim.PatNum,ClaimNum=claim.ClaimNum,CarrierNum=scenario.Carrier1.CarrierNum,ClearingHouseNum=_clearinghouseNum,Etype=EtransType.ClaimAck_CA,AckCode="A",Note="",
				EtransMessageTextNum=EtransMessageTexts.Insert(new EtransMessageText { MessageText=answer }) });
			Etranss.Insert(new Etrans { PatNum=claim.PatNum,ClaimNum=claim.ClaimNum,CarrierNum=scenario.Carrier1.CarrierNum,ClearingHouseNum=_clearinghouseNum,Etype=EtransType.Claim_CA,AckCode="",Note="",AckEtransNum=ackEtransNum,
				OfficeSequenceNumber=int.Parse(message.Substring(12,6),CultureInfo.InvariantCulture),EtransMessageTextNum=EtransMessageTexts.Insert(new EtransMessageText { MessageText=message }) });
		}

		private void AssertSeen(Claim claim,CanadaScenario scenario,string message,string answer) {
			MessageSeen? messageSeen=ReadMessage(claim.ClaimNum);
			Assert.IsNotNull(messageSeen,"Insurance Claims doesn't list the message.");
			Say("Insurance Claims: "+messageSeen!.Row);
			StringAssert.Contains(messageSeen.Row,scenario.Carrier1.CarrierName);
			StringAssert.Contains(messageSeen.Row,"Tremblay-C\u00f4t\u00e9");
			Assert.AreEqual(int.Parse(message.Substring(12,6),CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),messageSeen.Number,"The message's number.");
			Assert.AreEqual(WithoutBlanks(message),WithoutBlanks(messageSeen.Text),"The text of the message, as the network's service got it.");
			Assert.AreEqual(WithoutBlanks(answer),WithoutBlanks(messageSeen.Answer),"The carrier's answer.");
		}

		///<summary>Reads the claim until it has the status, or a minute has passed: the server may enter a payment a little later.</summary>
		private void AssertClaim(Claim claim,string status,double? paid) {
			if(!_isReal) {
				return;
			}
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(Claims.GetClaim(claim.ClaimNum).ClaimStatus!=status && stopwatch.Elapsed<TimeSpan.FromMinutes(1)) {
				Thread.Sleep(1000);
			}
			Claim claimNow=Claims.GetClaim(claim.ClaimNum);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			Say("The claim is "+claimNow.ClaimStatus+"; paid: "+string.Join(", ",listClaimProcs.Select(x => x.Status+" "+x.InsPayAmt.ToString("F2",CultureInfo.InvariantCulture))));
			Assert.AreEqual(status,claimNow.ClaimStatus,"When the payment was Pending, a job of the server enters it, and a trial runs none.");
			if(paid!=null) {
				Assert.AreEqual(paid.Value,listClaimProcs.Sum(x => x.InsPayAmt),0.005);
			}
		}

		private void Work() {
			CultureInfo cultureInfo=Thread.CurrentThread.CurrentCulture;
			CanadaScenario? scenario=null;
			CanadaScenario? scenarioLate=null;//of its own: a procedure is on one claim
			CanadaScenario? scenarioLost=null;
			Claim claim=null!;
			Claim claimLate=null!;
			Claim claimLost=null!;
			Func<ApiArea,bool>? funcIsRouted=ApiRouting.FuncIsRoutedOverride;
			try {
				Arrange(() => {
					_kit=new CanadaKit();
					_clearinghouseNum=_kit.ClearinghouseClin.HqClearinghouseNum;
					ApiRouting.FuncIsRoutedOverride=funcIsRouted;//the kit has set its own
					if(!_isReal) {
						ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims && _isSending;
					}
					DataCore.NonQ("UPDATE clearinghouse SET ISA08='',ExportPath='',Password='',IsEraDownloadAllowed="+POut.Int((int)EraBehaviors.DownloadAndReceive)+",CommBridge="+POut.Int((int)EclaimsCommBridge.None)+" WHERE ClearinghouseNum="+POut.Long(_clearinghouseNum));
					scenario=CanadaScenario.New();
					claim=scenario.NewClaim();
					scenarioLate=CanadaScenario.New();
					claimLate=scenarioLate.NewClaim();
					scenarioLost=CanadaScenario.New();
					claimLost=scenarioLost.NewClaim();
				});
				ReadLists();
				LegacySender.FuncMakeJournalForTests=() => new LegacySendJournal(Path.Combine(_kit.Kit.Folder,"ClaimSends"),"trial.example.com:443",TimeProvider.System,Say);
				//1. Without a number: saved so, and nothing is written.
				Say("1. Setup without a software number: ["+string.Join(" / ",SaveSetup(""))+"]");
				Assert.AreEqual("|"+_kit.Kit.ExportPath+"|ITRANS2|Canadian",ReadSetup());
				Assert.IsFalse(Send(claim,out string shown).IsSent);
				Assert.AreEqual(CdaCertification.TextNoSoftwareNumber,shown);
				Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length,"A file was written.");
				Assert.IsNull(ReadMessage(claim.ClaimNum),"A message is listed that never was.");
				AssertClaim(claim,"W",0);
				//2. The number is typed, saved and read back.
				SaveSetup(NUMBER_TYPED);
				string setup=ReadSetup();
				Say("2. Setup read back: "+setup);
				Assert.AreEqual(NUMBER_TYPED+"|"+_kit.Kit.ExportPath+"|ITRANS2|Canadian",setup);
				//3. The claim goes as a file, and its payment comes back at once.
				string answer="";
				CanadianSendResult canadianSendResult=null!;
				_kit.WithService(x => answer=CanadaKit.Eob(x,scenario!.Carrier1.ElectID,96550,new[] { 51232,10000,4500 }),() => canadianSendResult=Send(claim,out shown));
				Assert.IsTrue(canadianSendResult.IsSent,shown);
				string message=_kit.ListMessages.Single();
				Assert.AreEqual(NUMBER_TYPED,message.Substring(28,3),"Field A06.");
				Assert.AreEqual(("01",scenario!.Carrier1.ElectID),(message.Substring(20,2),message.Substring(22,6)),"A claim, to this carrier.");
				StringAssert.Contains(message,"Tremblay-C\u00f4t\u00e9");
				Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length,"Something is left in the folder.");
				answer=answer.Substring(8);//without what the service writes before it
				Assert.AreEqual(answer,canadianSendResult.ResponseText);
				Say("3. Sent with the number "+message.Substring(12,6)+"; the payment: "+canadianSendResult.Outcome?.Eob+" "+canadianSendResult.Outcome?.EobReason);
				if(_isReal) {
					Assert.IsNotNull(canadianSendResult.Outcome,"The server did not say what it made of the answer.");
					CollectionAssert.Contains(new[] { "Posted","Pending" },canadianSendResult.Outcome!.Eob,canadianSendResult.Outcome.EobReason);
				}
				MakeTransaction(claim,scenario,message,answer);
				AssertSeen(claim,scenario,message,answer);
				AssertClaim(claim,"R",657.32);
				//4. No answer in time, and it comes later.
				_kit.ListMessages.Clear();
				CanadaKit.WaitForAnswer=TimeSpan.FromSeconds(2);
				_kit.WithService(x => null,() => Assert.IsFalse(Send(claimLate,out shown).IsSent));
				StringAssert.Contains(shown,"If the answer still comes, Open PMS records it by itself.");
				string messageLate=_kit.ListMessages.Single();
				Assert.AreEqual(NUMBER_TYPED,messageLate.Substring(28,3));
				Assert.AreNotEqual(message.Substring(12,6),messageLate.Substring(12,6),"Each message has a number of its own.");
				string answerLate=CanadaKit.ClaimAck(messageLate,scenarioLate!.Carrier1.ElectID);
				_kit.WriteAnswer("."+messageLate.Substring(15,3),answerLate);
				_isSending=true;
				CanadaKit.Recover();
				_isSending=false;
				Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath).Length,"The late answer was not read.");
				Assert.AreEqual(0,Directory.GetFiles(Path.Combine(_kit.Kit.Folder,"ClaimSends")).Length,"The server has not taken the late answer.");
				Say("4. The late answer was read in.");
				MakeTransaction(claimLate,scenarioLate,messageLate,answerLate.Substring(8));
				AssertSeen(claimLate,scenarioLate,messageLate,answerLate.Substring(8));
				AssertClaim(claimLate,"S",0);
				//5. No answer at all: staff settle it, and send it again.
				_kit.ListMessages.Clear();
				_kit.WithService(x => null,() => Assert.IsFalse(Send(claimLost,out shown).IsSent));
				StringAssert.Contains(shown,"If the answer still comes, Open PMS records it by itself.");
				string messageLost=_kit.ListMessages.Single();
				Assert.IsFalse(Send(claimLost,out shown).IsSent,"A claim that may have gone must not go again by itself.");
				Assert.AreEqual(1,_kit.ListMessages.Count);
				Assert.AreEqual(0,Directory.GetFiles(_kit.Kit.ExportPath,"input.*").Length);
				Say("5. Settled by staff: ["+string.Join(" / ",SettleNotSent(claimLost))+"]");
				AssertClaim(claimLost,"W",0);
				_kit.ListMessages.Clear();
				_kit.WithService(x => CanadaKit.ClaimAck(x,scenarioLost!.Carrier1.ElectID),() => Assert.IsTrue(Send(claimLost,out shown).IsSent,shown));
				string messageAgain=_kit.ListMessages.Single();
				Assert.AreNotEqual(messageLost.Substring(12,6),messageAgain.Substring(12,6),"It goes with a number of its own.");
				string answerAgain=CanadaKit.ClaimAck(messageAgain,scenarioLost!.Carrier1.ElectID).Substring(8);
				MakeTransaction(claimLost,scenarioLost,messageAgain,answerAgain);
				AssertSeen(claimLost,scenarioLost,messageAgain,answerAgain);
				AssertClaim(claimLost,"S",0);
				Say("GOOD");
			}
			finally {
				_isSending=false;
				LegacySender.FuncMakeJournalForTests=null;
				Arrange(() => {
					_kit?.Dispose();
					ApiRouting.FuncIsRoutedOverride=funcIsRouted;
					if(_isReal) {
						Delete(scenario);
						Delete(scenarioLate);
						Delete(scenarioLost);
					}
				});
				Thread.CurrentThread.CurrentCulture=cultureInfo;
			}
		}

		///<summary>Only what was made here. The procedure codes 99901 to 99905 stay, as the kit's next reset finds them.</summary>
		private void Delete(CanadaScenario? scenario) {
			if(_clearinghouseNum>0) {
				DataCore.NonQ("DELETE FROM clearinghouse WHERE ClearinghouseNum="+POut.Long(_clearinghouseNum)+" AND Description='Synthetic clearinghouse'");
			}
			if(scenario==null) {
				return;
			}
			string patNums=POut.Long(scenario.Patient_.PatNum)+","+POut.Long(scenario.Spouse.PatNum);
			DataCore.NonQ("DELETE FROM etransmessagetext WHERE EtransMessageTextNum IN(SELECT EtransMessageTextNum FROM etrans WHERE EtransMessageTextNum>0 AND PatNum IN("+patNums+"))");
			foreach(string table in new[] { "etrans","claimproc","claim","procedurelog","patplan" }) {
				DataCore.NonQ("DELETE FROM "+table+" WHERE PatNum IN("+patNums+")");
			}
			DataCore.NonQ("DELETE FROM inssub WHERE Subscriber IN("+patNums+")");
			DataCore.NonQ("DELETE FROM insplan WHERE PlanNum="+POut.Long(scenario.Plan1.PlanNum));
			DataCore.NonQ("DELETE FROM carrier WHERE CarrierNum="+POut.Long(scenario.Carrier1.CarrierNum));
			DataCore.NonQ("DELETE FROM canadiannetwork WHERE CanadianNetworkNum="+POut.Long(scenario.Network.CanadianNetworkNum));
			DataCore.NonQ("DELETE FROM provider WHERE ProvNum IN("+POut.Long(scenario.ProviderTreat.ProvNum)+","+POut.Long(scenario.ProviderBill.ProvNum)+")");
			DataCore.NonQ("DELETE FROM patient WHERE PatNum IN("+patNums+")");
		}
		#endregion The steps
	}
}
