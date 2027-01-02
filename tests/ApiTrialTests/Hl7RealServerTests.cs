// The exchange of HL7 messages with the trial's real OpenPMS API, in the windows that staff use (docs/specs/api-hl7.md): a connection set up, one that doesn't run with its whole reason, a message out, one in with its effect, one that
// could not be taken, and one that could not be sent and is sent again. The other program is a small listener beside the server (scratch tools of the trial). Synthetic data only, and only what is made here is deleted again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Hl7;
using OpenPmsDentalBusiness.HL7;
using UnitTestsCore;

namespace ApiTrialTests {
	///<summary>Runs when OPMS_TRIAL_HL7 names the two ports, as "58460,58450": where the other program listens, and where the server is to listen. Both are of the server's own computer, 127.0.0.1 there, and this test connects to neither: what
	///it has to know stands in the practice's database and in the windows. It needs a server with its clock, which exchanges the messages, and runs alone in its process: it connects the program itself.</summary>
	[TestClass]
	public class Hl7RealServerTests {
		public const string VARIABLE_PORTS="OPMS_TRIAL_HL7";
		///<summary>Nothing listens there.</summary>
		private const string PORT_CLOSED="1";
		private readonly List<string> _listReport=new List<string>();
		private readonly List<string> _listFailed=new List<string>();
		///<summary>The other program knows its part by the patients' names.</summary>
		private readonly string _lName="Hl7trial"+DateTime.Now.ToString("HHmmss",CultureInfo.InvariantCulture);
		private readonly Dictionary<string,long> _dictPatNums=new Dictionary<string,long>();
		private long _hL7DefNum;

		public TestContext TestContext { get; set; }=null!;

		private static void Connect() {
			TrialSettings trialSettings=TrialSettings.ReadFromVariable()!;
			TrialDatabaseAddress address=trialSettings.DatabaseRouted;
			TrialGuard.CheckDatabase(address);
			TrialCulture.Set();
			RemotingClient.MiddleTierRole=MiddleTierRole.ClientDirect;
			ApiRouting.FuncIsRoutedOverride=x => false;
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			new DataConnection().SetDb(address.Host+":"+address.Port.ToString(CultureInfo.InvariantCulture),address.Name,address.User,address.Password,"","",DatabaseType.MySql,true,
				address.Port==DevDbTls.PORT ? DevDbTls.GetSslCa(address.Host) : "");
			Security.CurComputerName="HL7-TRIAL";
			RoutedConnection.Connect(trialSettings,ApiRouting.AreasOfRelease.Where(x => x!=ApiArea.Email).ToArray());
			Userod userod=null!;
			RoutedConnection.Arrange(() => userod=Userods.GetUserByName(TrialUser.Administrator,false));
			Security.CurUser=userod;
			Clinics.SetClinicNum(0);
			ApiConnection.NoteSignIn(userod,ApiAuthMethod.Password);
			ApiConnection.GetSession();
		}

		private void Say(string text) {
			_listReport.Add(DateTime.Now.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+" "+text);
		}

		///<summary>One thing that has to go. The others go on after a failure, so that one run says all. False when it failed.</summary>
		private bool Step(string what,Action action) {
			Say("-- "+what);
			try {
				action();
				Say("   GOOD");
				return true;
			}
			catch(Exception ex) {
				_listFailed.Add(what);
				Say("   FAILED: "+(ex is UnitTestAssertException ? ex.Message : ex.ToString()));
				return false;
			}
		}

		private static DataTable Ask(string command) {
			DataTable table=null!;
			RoutedConnection.Arrange(() => table=DataCore.GetTable(command));
			return table;
		}

		private static void WaitFor(Func<bool> func,int seconds,Func<string> funcSayNow) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(seconds);
			while(!func()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"Not within "+seconds+" seconds. Now: "+funcSayNow());
				Thread.Sleep(2000);
			}
		}

		#region The windows
		///<summary>Opens the window, does something in it and closes it if it is still there. Returns the message boxes.</summary>
		private List<string> InWindow(Func<Form> funcMake,Action<Form> action) {
			Exception? exception=null;
			List<string> listBoxes=WindowRig.Run(() => {
				using Form form=funcMake();
				form.ShowDialog();
			},form => {
				if(!(form is FormHL7DefEdit || form is FormHL7MsgEdit || form is FormPatientEdit)) {
					return false;//a message box: it is written down and closed
				}
				form.BeginInvoke((Action)(() => {
					try {
						action(form);
					}
					catch(Exception ex) {
						exception=ex;
					}
					if(!form.IsDisposed && form.Visible) {
						form.Close();
					}
				}));
				return true;
			});
			listBoxes.RemoveAll(x => x.StartsWith("(Form",StringComparison.Ordinal));
			foreach(string text in listBoxes.Where(x => x.Length<1000)) {
				Say("   a window said: "+text.Replace("\r\n"," / "));
			}
			if(exception!=null) {
				throw new InvalidOperationException("In the window: "+exception.Message,exception);
			}
			return listBoxes;
		}

		private static HL7Def GetDefinition(long hL7DefNum) {
			HL7Defs.RefreshCache();
			return HL7Defs.GetDeepCustomList().Single(x => x.HL7DefNum==hL7DefNum);
		}

		///<summary>HL7 Def Edit, as staff fill it in. Returns what it said after Save.</summary>
		private List<string> SaveDefinition(string portIn,string portOut,bool isEnabled=true) {
			return InWindow(() => new FormHL7DefEdit { HL7DefCur=GetDefinition(_hL7DefNum) },form => {
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkEnabled").Checked=isEnabled;
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboModeTx").SelectedIndex=(int)ModeTxHL7.TcpIp;
				WindowRig.Get<Control>(form,"textInPathOrSocket").Text=portIn;
				WindowRig.Get<Control>(form,"textOutPathSocketOrDir").Text="127.0.0.1:"+portOut;
				WindowRig.Get<Control>(form,"textAllowedAddresses").Text="127.0.0.1";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult,"The window did not take the definition.");
			});
		}

		///<summary>What stands beside Connection when the window is opened again.</summary>
		private string ReadConnection(out bool isWhole) {
			string text="";
			bool isWholeShown=false;
			InWindow(() => new FormHL7DefEdit { HL7DefCur=GetDefinition(_hL7DefNum) },form => {
				TextBox textBox=WindowRig.Get<TextBox>(form,"textExchange");
				text=textBox.Visible ? textBox.Text : "(not shown)";
				isWholeShown=TextRenderer.MeasureText(text,textBox.Font,new Size(textBox.ClientSize.Width-SystemInformation.VerticalScrollBarWidth,int.MaxValue),TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl).Height
					<=textBox.ClientSize.Height;
			});
			isWhole=isWholeShown;
			return text;
		}

		///<summary>Saves the patient in Edit Patient Information, which tells the other program.</summary>
		private void SavePatient(string fName) {
			long patNum=_dictPatNums[fName];
			InWindow(() => {
				Patient patient=Patients.GetPat(patNum);
				return new FormPatientEdit { Patient=patient,Family=Patients.GetFamily(patNum) };
			},form => {
				WindowRig.Get<Control>(form,"textPreferred").Text="Trial";
				WindowRig.Call(form,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,form.DialogResult,"The patient was not saved.");
			});
		}

		private (string status,string note,string button) ReadMessage(long hL7MsgNum,bool isButtonPressed=false) {
			(string,string,string) shown=("","","");
			InWindow(() => new FormHL7MsgEdit { HL7MsgCur=HL7Msgs.GetOne(hL7MsgNum) },form => {
				OpenPmsDental.UI.Button butRetry=WindowRig.Get<OpenPmsDental.UI.Button>(form,"butRetry");
				if(isButtonPressed) {
					Assert.IsTrue(butRetry.Visible,"The button isn't there.");
					WindowRig.Call(form,"butRetry_Click");
				}
				shown=(WindowRig.Get<Control>(form,"textHL7Status").Text,WindowRig.Get<Control>(form,"textNote").Text,butRetry.Visible ? butRetry.Text : "");
			});
			Say("   HL7 Message "+hL7MsgNum+": "+shown.Item1+"; button: "+shown.Item3+"; note: "+shown.Item2);
			return shown;
		}
		#endregion The windows

		#region The messages
		///<summary>The newest message to the other program about a patient. 0: none.</summary>
		private long GetOutgoing(string fName,out HL7MessageStatus hL7MessageStatus) {
			DataTable table=Ask("SELECT HL7MsgNum,HL7Status FROM hl7msg WHERE PatNum="+POut.Long(_dictPatNums[fName])+" AND HL7Status IN (0,1,2) ORDER BY HL7MsgNum DESC LIMIT 1");
			hL7MessageStatus=table.Rows.Count==0 ? HL7MessageStatus.OutPending : (HL7MessageStatus)PIn.Int(table.Rows[0]["HL7Status"].ToString());
			return table.Rows.Count==0 ? 0 : PIn.Long(table.Rows[0]["HL7MsgNum"].ToString());
		}

		private long WaitForOutgoing(string fName,HL7MessageStatus hL7MessageStatusWanted,int seconds) {
			long hL7MsgNum=0;
			HL7MessageStatus hL7MessageStatus=HL7MessageStatus.OutPending;
			WaitFor(() => (hL7MsgNum=GetOutgoing(fName,out hL7MessageStatus))>0 && hL7MessageStatus==hL7MessageStatusWanted,seconds,() => hL7MsgNum==0 ? "no message was written" : "message "+hL7MsgNum+" is "+hL7MessageStatus);
			return hL7MsgNum;
		}

		///<summary>The newest message that the other program sent about a name.</summary>
		private long WaitForIncoming(string fName,HL7MessageStatus hL7MessageStatusWanted,int seconds) {
			DataTable table=null!;
			WaitFor(() => {
				table=Ask("SELECT HL7MsgNum,HL7Status FROM hl7msg WHERE HL7Status IN (3,4) AND MsgText LIKE '%"+POut.String(_lName+"^"+fName)+"%' ORDER BY HL7MsgNum DESC LIMIT 1");
				return table.Rows.Count>0 && PIn.Int(table.Rows[0]["HL7Status"].ToString())==(int)hL7MessageStatusWanted;
			},seconds,() => table.Rows.Count==0 ? "no message came in" : "message "+table.Rows[0]["HL7MsgNum"]+" is "+(HL7MessageStatus)PIn.Int(table.Rows[0]["HL7Status"].ToString()));
			return PIn.Long(table.Rows[0]["HL7MsgNum"].ToString());
		}

		private (string address,string phone) ReadPatient(string fName) {
			DataRow dataRow=Ask("SELECT Address,HmPhone FROM patient WHERE PatNum="+POut.Long(_dictPatNums[fName])).Rows[0];
			return (dataRow["Address"].ToString()!,new string(dataRow["HmPhone"].ToString()!.Where(char.IsDigit).ToArray()));
		}
		#endregion The messages

		private void Arrange() {
			RoutedConnection.Arrange(() => {
				void Add(string key,string fName) {
					Patient patient=PatientT.CreatePatient(lName:_lName,fName:fName,priProvNum:1);
					Patient patientOld=patient.Copy();
					(patient.Address,patient.City,patient.State,patient.Zip,patient.HmPhone,patient.Birthdate)=("1 Old Street","Sampletown","WA","98000","5555550101",new DateTime(1980,1,1));
					Patients.Update(patient,patientOld);
					_dictPatNums[key]=patient.PatNum;
				}
				Add("Echo","Echo");
				Add("Twin","Twin");
				Add("Twin2","Twin");//the same name and birth date
				Add("Refuse","Refuse");
			});
		}

		private void CleanUp() {
			if(_hL7DefNum>0) {
				Step("Afterwards: the connection is turned off",() => SaveDefinition("58450",PORT_CLOSED,isEnabled:false));
			}
			RoutedConnection.Arrange(() => {//only what was made here
				if(_hL7DefNum>0) {
					DataCore.NonQ("DELETE hl7deffield FROM hl7deffield INNER JOIN hl7defsegment USING (HL7DefSegmentNum) INNER JOIN hl7defmessage USING (HL7DefMessageNum) WHERE hl7defmessage.HL7DefNum="+POut.Long(_hL7DefNum));
					DataCore.NonQ("DELETE hl7defsegment FROM hl7defsegment INNER JOIN hl7defmessage USING (HL7DefMessageNum) WHERE hl7defmessage.HL7DefNum="+POut.Long(_hL7DefNum));
					DataCore.NonQ("DELETE FROM hl7defmessage WHERE HL7DefNum="+POut.Long(_hL7DefNum));
					DataCore.NonQ("DELETE FROM hl7def WHERE HL7DefNum="+POut.Long(_hL7DefNum));
				}
				DataCore.NonQ("DELETE FROM hl7msg WHERE MsgText LIKE '%"+POut.String(_lName)+"^%'");
				DataCore.NonQ("DELETE FROM patient WHERE LName='"+POut.String(_lName)+"'");
			});
		}

		[TestMethod]
		[Timeout(1800000)]
		public void MessagesGoBothWays_AndAFailureIsSeenAndCured() {
			string ports=Environment.GetEnvironmentVariable(VARIABLE_PORTS)??"";
			if(ports=="") {
				Assert.Inconclusive("API trial, HL7: NOT RUN. "+VARIABLE_PORTS+" names no ports.");
			}
			string[] arrayPorts=ports.Split(',');
			Assert.AreEqual(2,arrayPorts.Length,VARIABLE_PORTS+": where the other program listens, a comma, and where the server is to listen.");
			(string portOther,string portServer)=(arrayPorts[0].Trim(),arrayPorts[1].Trim());
			if(string.IsNullOrEmpty(Environment.GetEnvironmentVariable(TrialSettings.VARIABLE_FILE))) {
				Assert.Inconclusive("API trial, HL7: NOT RUN. "+TrialSettings.VARIABLE_FILE+" names no settings.");
			}
			Connect();
			try {
				SystemCapabilities systemCapabilities=ApiConnection.GetCapabilitiesOpening()!;
				Say("Server: "+systemCapabilities.Implementation+" "+systemCapabilities.Version+", API "+systemCapabilities.ApiVersion);
				Assert.IsTrue(Hl7Calls.IsExchanged(Hl7Exchange.Definition),"The server doesn't list Hl7Interface on /hl7msgs: whoever runs it turns the exchange on.");
				Assert.IsFalse(HL7Defs.IsExistingHL7Enabled(),"The trial's start has an enabled definition already.");
				Arrange();
				if(!Step("The built-in definition is copied",() => {
					HL7Def hL7Def=HL7Defs.GetDeepInternalList().Single(x => x.InternalType==HL7InternalType.HL7v2_6);
					(hL7Def.IsInternal,hL7Def.IsEnabled,hL7Def.Description,hL7Def.ShowDemographics)=(false,false,"HL7 trial",HL7ShowDemographics.Change);
					_hL7DefNum=HL7Defs.InsertDeep(hL7Def);
					Assert.IsTrue(_hL7DefNum>0);
				})) {
					return;
				}
				Step("One that doesn't run is saved, and the window says the whole reason",() => {
					List<string> listBoxes=SaveDefinition(portServer,PORT_CLOSED);
					Assert.IsTrue(listBoxes.Exists(x => x.Contains("the connection does not work yet")),"Save said nothing of it.");
					string text=ReadConnection(out bool isWhole);
					Say("   Connection: "+text);
					StringAssert.StartsWith(text,"Not running.");
					Assert.IsTrue(text.Length>"Not running. ".Length+15,"There is no reason.");
					Assert.IsTrue(isWhole,"The box doesn't hold the whole text.");
				});
				Step("With the right address it runs",() => {
					SaveDefinition(portServer,portOther);
					string text="";
					WaitFor(() => (text=ReadConnection(out _)).StartsWith("Running.",StringComparison.Ordinal),120,() => text);
					Say("   Connection: "+text);
				});
				Step("A message goes out",() => {
					SavePatient("Echo");
					long hL7MsgNum=WaitForOutgoing("Echo",HL7MessageStatus.OutSent,120);
					Assert.AreEqual("Sent",ReadMessage(hL7MsgNum).status);
				});
				Step("One comes in, and the patient has what it says",() => {
					long hL7MsgNum=WaitForIncoming("Echo",HL7MessageStatus.InProcessed,120);
					Assert.AreEqual("Processed",ReadMessage(hL7MsgNum).status);
					Assert.AreEqual(("77 Example Lane","5555550177"),ReadPatient("Echo"));
				});
				Step("One that fits two patients is not taken, with the reason; once that is put right it is",() => {
					SavePatient("Twin");
					long hL7MsgNum=WaitForIncoming("Twin",HL7MessageStatus.InFailed,180);
					(string status,string note,string button)=ReadMessage(hL7MsgNum);
					Assert.AreEqual(("Not Processed","Process Again"),(status,button));
					Assert.IsTrue(note.Length>20,"There is no reason in the note.");
					Assert.AreEqual("Not Processed",ReadMessage(hL7MsgNum,isButtonPressed:true).status,"Nothing was put right yet.");
					Assert.AreEqual(("1 Old Street","5555550101"),ReadPatient("Twin"));
					RoutedConnection.Arrange(() => DataCore.NonQ("UPDATE patient SET Birthdate='1981-02-02' WHERE PatNum="+POut.Long(_dictPatNums["Twin2"])));
					(string statusAfter,_,string buttonAfter)=ReadMessage(hL7MsgNum,isButtonPressed:true);
					Assert.AreEqual(("Processed",""),(statusAfter,buttonAfter));
					Assert.AreEqual("5555550178",ReadPatient("Twin").phone);
					Assert.AreEqual("5555550101",ReadPatient("Twin2").phone,"The other one of that name.");
				});
				Step("One that the other program refuses five times is not sent; sent again, it arrives",() => {
					SavePatient("Refuse");
					long hL7MsgNum=WaitForOutgoing("Refuse",HL7MessageStatus.OutFailed,300);
					(string status,string note,string button)=ReadMessage(hL7MsgNum);
					Assert.AreEqual(("Not Sent","Send Again"),(status,button));
					Assert.IsTrue(note.Length>20,"There is no reason in the note.");
					Assert.AreEqual("To Be Sent",ReadMessage(hL7MsgNum,isButtonPressed:true).status);
					Assert.AreEqual(hL7MsgNum,WaitForOutgoing("Refuse",HL7MessageStatus.OutSent,120),"It is the same message.");
					Assert.AreEqual("Sent",ReadMessage(hL7MsgNum).status);
				});
			}
			catch(Exception ex) {
				Say("STOPPED: "+ex);
				throw;
			}
			finally {
				try {
					CleanUp();
				}
				catch(Exception ex) {
					Say("Not all of it was deleted: "+ex);
				}
				string folder=Path.Combine(Path.GetTempPath(),"opms-api-trial");
				Directory.CreateDirectory(folder);
				File.WriteAllLines(Path.Combine(folder,"hl7.txt"),_listReport);
				_listReport.ForEach(x => TestContext.WriteLine(x.Replace("{","{{").Replace("}","}}")));
			}
			Assert.AreEqual("",string.Join("; ",_listFailed),string.Join("\r\n",_listReport));
		}
	}
}
