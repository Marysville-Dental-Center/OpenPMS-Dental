// LEGACY-SEND, slice LS-6 (docs/specs/legacy-claims-sending.md, section 8.3): Insurance Claims, Edit Claim and Clearinghouses opened on this run's scratch database, with claims that the program is sending or that
// may have gone. The OpenPMS API is a stand-in, and nothing is sent or printed. With the setting off the windows are as they were. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using Shared.Tests;
using UnitTestsCore;
using Claim=OpenPmsDentalBusiness.Claim;

namespace ODOPTSTests {
	[TestClass]
	public class LegacyOpenSendsWindowTests {
		private ClockForTests _clock=null!;
		private FakeLegacySendApi _api=null!;
		private string _folderJournal="";
		private readonly List<long> _listClaimNums=new List<long>();
		private Func<ApiArea,bool>? _funcIsRoutedBefore;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
			Security.CurUser=AccessRig.NewUser("Synthetic-LS6",null,AccessRig.NewGroup(EnumPermType.ClaimView,EnumPermType.ClaimSend,EnumPermType.ClaimSentEdit,EnumPermType.Setup));
			_clock=new ClockForTests();
			_api=new FakeLegacySendApi(_clock) { UserNum=Security.CurUser.UserNum };
			_folderJournal=Path.Combine(Path.GetTempPath(),"opms-ls6-"+Guid.NewGuid().ToString("N"));
			LegacySender.FuncMakeApiForTests=() => _api;
			LegacySender.FuncMakeJournalForTests=() => new LegacySendJournal(_folderJournal,"api.example.com:8443",TimeProvider.System,x => { });
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=_funcIsRoutedBefore;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			LegacySender.FuncMakeApiForTests=null;
			LegacySender.FuncMakeJournalForTests=null;
			if(_listClaimNums.Count>0) {//they would wait in every other test's list
				string claimNums=string.Join(",",_listClaimNums);
				DataCore.NonQ("DELETE FROM claimproc WHERE ClaimNum IN("+claimNums+")");
				DataCore.NonQ("DELETE FROM claim WHERE ClaimNum IN("+claimNums+")");
			}
			if(Directory.Exists(_folderJournal)) {
				Directory.Delete(_folderJournal,recursive:true);//this test's own
			}
		}

		#region The stand-ins
		private Claim NewClaim(string lastName) {
			Patient patient=PatientT.CreatePatient(lastName);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Mutual");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50);
			Claim claim=ClaimT.CreateClaim(new List<Procedure> { procedure },insuranceInfo);
			DataCore.NonQ("UPDATE claim SET ClaimStatus='W' WHERE ClaimNum="+POut.Long(claim.ClaimNum));
			_listClaimNums.Add(claim.ClaimNum);
			return Claims.GetClaim(claim.ClaimNum);
		}

		private LegacyClaimSend Begin(params Claim[] arrayClaims) {
			LegacyClaimSend legacyClaimSend=_api.Begin(new BeginLegacyClaimSendRequest { ClaimNums=arrayClaims.Select(x => x.ClaimNum).ToList(),ClearinghouseNum=1,Context="SendClaims",
				ComputerName="WORKSTATION-2" },Guid.NewGuid().ToString("N"));
			legacyClaimSend.UserName="Sample";
			return legacyClaimSend;
		}

		private LegacyClaimSend BeginUnknown(params Claim[] arrayClaims) {
			LegacyClaimSend legacyClaimSend=Begin(arrayClaims);
			_clock.Advance(TimeSpan.FromMinutes(16));
			_api.ListOpen(0);
			return legacyClaimSend;
		}

		private static void TheProgramSendsForTheApi() {
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			ApiClaims.FuncIsSendingTheApisOverride=() => false;
		}

		///<summary>Opens the window as staff do, off the screen, and lets the test use it. The texts of the message boxes.</summary>
		private static List<string> InWindow<T>(Func<T> funcMake,Action<T> action,params DialogResult[] arrayAnswers) where T : FormODBase {
			return AccessRig.Run(() => {
				using T formODBase=funcMake();
				formODBase.StartPosition=FormStartPosition.Manual;
				formODBase.Location=new Point(-6000,0);
				formODBase.ShowInTaskbar=false;
				formODBase.ShowDialog();
			},arrayAnswers.Length==0 ? null : arrayAnswers,form => {
				if(form is T formT) {
					action(formT);
				}
			});
		}

		///<summary>The readings come beside the window: its messages are handled until then.</summary>
		private static void WaitFor(Func<bool> funcIsDone,string what) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!funcIsDone()) {
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(30),"It did not come: "+what);
				Application.DoEvents();
				Thread.Sleep(10);
			}
		}

		private static string GetCell(FormClaimsSend formClaimsSend,Claim claim,string heading) {
			GridOD gridMain=AccessRig.Get<GridOD>(formClaimsSend,"gridMain");
			GridRow gridRow=gridMain.ListGridRows.Single(x => ((ClaimSendQueueItem)x.Tag).ClaimNum==claim.ClaimNum);
			return gridRow.Cells[gridMain.Columns.ToList().FindIndex(x => x.Heading==heading)].Text;
		}

		private static List<long> GetSelected(FormClaimsSend formClaimsSend) {
			return AccessRig.Get<GridOD>(formClaimsSend,"gridMain").SelectedTags<ClaimSendQueueItem>().Select(x => x.ClaimNum).OrderBy(x => x).ToList();
		}

		private static void Select(FormClaimsSend formClaimsSend,params Claim[] arrayClaims) {
			AccessRig.Call(formClaimsSend,"SelectClaims",arrayClaims.Select(x => x.ClaimNum).ToList());
		}

		///<summary>The right-click menu's items that show, as it opens.</summary>
		private static List<ToolStripItem> OpenMenu(FormClaimsSend formClaimsSend) {
			AccessRig.Call(formClaimsSend,"MenuItemPopup",formClaimsSend,EventArgs.Empty);
			return AccessRig.Get<ContextMenuStrip>(formClaimsSend,"contextMenuStatus").Items.Cast<ToolStripItem>().Where(x => x.Available).ToList();
		}
		#endregion The stand-ins

		#region Insurance Claims
		[TestMethod]
		public void InsuranceClaims_ShowsWhatIsOpen_AndSettlesIt() {
			Claim claimWaiting=NewClaim("Waiting"),claimSending=NewClaim("Sending"),claimUnknown=NewClaim("Unknown"),claimOther=NewClaim("Other");
			BeginUnknown(claimUnknown);
			Begin(claimSending);
			TheProgramSendsForTheApi();
			List<string> listMessages=InWindow(() => new FormClaimsSend(),form => {
				WaitFor(() => GetCell(form,claimUnknown,"Missing Info").StartsWith("May have been sent ("),"the open sends");
				StringAssert.EndsWith(GetCell(form,claimUnknown,"Missing Info"),"Settle it before sending again.");
				StringAssert.StartsWith(GetCell(form,claimSending,"Missing Info"),"Being sent since ");
				StringAssert.EndsWith(GetCell(form,claimSending,"Missing Info"),"by Sample on WORKSTATION-2");
				Assert.IsFalse(GetCell(form,claimWaiting,"Missing Info").Contains("sent"));
				Select(form,claimUnknown);
				CollectionAssert.IsSubsetOf(new[] { "It Went Out","It Did Not Go Out" },OpenMenu(form).Select(x => x.Text).ToList());
				Select(form,claimUnknown,claimWaiting);
				Assert.IsFalse(OpenMenu(form).Any(x => x.Text.StartsWith("It ")),"Not clear which claims the answer would be about.");
				//Send and Print leave the open ones out, say why and keep the others selected
				Select(form,claimUnknown,claimSending,claimWaiting);
				AccessRig.Call(form,"SendEclaimsToClearinghouse",0L);
				CollectionAssert.AreEqual(new[] { claimWaiting.ClaimNum },GetSelected(form));
				Select(form,claimUnknown,claimOther);
				AccessRig.Call(form,"toolBarButPrint_Click");
				CollectionAssert.AreEqual(new[] { claimOther.ClaimNum },GetSelected(form));
				//It did not go out: it waits as before
				Select(form,claimUnknown);
				OpenMenu(form).Single(x => x.Text=="It Did Not Go Out").PerformClick();
				WaitFor(() => !GetCell(form,claimUnknown,"Missing Info").StartsWith("May have"),"the claim waits again");
				StringAssert.StartsWith(GetCell(form,claimSending,"Missing Info"),"Being sent since ","The other one is shown as before.");
			});
			Assert.AreEqual(3,listMessages.Count,string.Join("\r\n---\r\n",listMessages));
			StringAssert.StartsWith(listMessages[0],"These claims are not sent or printed now:");
			StringAssert.Contains(listMessages[0],"The other claims stay selected: click again for them.");
			StringAssert.Contains(listMessages[1],"Then right-click them in Insurance Claims and click It Went Out or It Did Not Go Out.");
			StringAssert.EndsWith(listMessages[2],"Did the payer or the clearinghouse say that they do not have it?");
			Assert.IsTrue(listMessages.All(x => Regex.IsMatch(x,"- The claim of (Doe|Smith|Johnson), [A-Z][a-z]+, ") && !Regex.IsMatch(x,@"[Cc]laim #?[0-9]")),"By the patient's name, without numbers.\r\n"+string.Join("\r\n---\r\n",listMessages));
			StringAssert.EndsWith(_api.ListSettled.Single()," NotSent "+claimUnknown.ClaimNum);
			Assert.AreEqual(2,_api.ListSends.Count,"Nothing was sent.");
			Assert.AreEqual(0,Etranss.GetAllForOneClaim(claimOther.ClaimNum).Count,"Nothing was printed.");
		}

		[TestMethod]
		public void InsuranceClaims_WithTheSettingOff_AsksNothing_AndShowsNothing() {
			Claim claim=NewClaim("Waiting");
			BeginUnknown(claim);
			_api.CountCalls=0;
			InWindow(() => new FormClaimsSend(),form => {
				Application.DoEvents();
				Assert.IsFalse(GetCell(form,claim,"Missing Info").Contains("sent"));
				Select(form,claim);
				Assert.IsFalse(OpenMenu(form).Any(x => x.Text.StartsWith("It ")));
				Assert.IsFalse(AccessRig.Get<ContextMenuStrip>(form,"contextMenuStatus").Items.Cast<ToolStripItem>().Any(x => x.Text.StartsWith("It ")));
			});
			Assert.AreEqual(0,_api.CountCalls);
		}

		[TestMethod]
		public void TheApiAway_NothingIsPrinted_AndTheListIsUsable() {
			Claim claim=NewClaim("Waiting");
			TheProgramSendsForTheApi();
			_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
			List<string> listMessages=InWindow(() => new FormClaimsSend(),form => {
				Select(form,claim);
				AccessRig.Call(form,"toolBarButPrint_Click");
				CollectionAssert.AreEqual(new[] { claim.ClaimNum },GetSelected(form));
			});
			CollectionAssert.AreEqual(new[] { "The OpenPMS API does not answer, so no claim was sent or printed. Try again in a minute." },listMessages);
		}
		#endregion Insurance Claims

		#region Edit Claim
		private FormClaimEdit MakeEditClaim(Claim claim) {
			return new FormClaimEdit(Claims.GetClaim(claim.ClaimNum),Patients.GetPat(claim.PatNum),Patients.GetFamily(claim.PatNum));
		}

		[TestMethod]
		public void EditClaim_ShowsTheOpenSend_WithItsTwoButtons_AndKeepsWhatWasTyped() {
			Claim claim=NewClaim("Unknown");
			BeginUnknown(claim);
			TheProgramSendsForTheApi();
			List<string> listMessages=InWindow(() => MakeEditClaim(claim),form => {
				Label labelDeliveryState=AccessRig.Get<Label>(form,"labelDeliveryState");
				WaitFor(() => labelDeliveryState.Visible && labelDeliveryState.Text.StartsWith("May have been sent ("),"the open send");
				Control butWentOut=AccessRig.Get<Control>(form,"_butWentOut");
				Control butDidNotGoOut=AccessRig.Get<Control>(form,"_butDidNotGoOut");
				Assert.AreEqual(("It Went Out","It Did Not Go Out"),(butWentOut.Text,butDidNotGoOut.Text));
				Assert.IsTrue(butWentOut.Visible && butWentOut.Enabled && butDidNotGoOut.Visible && butDidNotGoOut.Enabled);
				foreach(string name in new[] { "butClaimsToSend","butSendAgain","butSendNow" }) {
					Assert.IsFalse(AccessRig.Get<Control>(form,name).Visible,name);
				}
				List<Control> listOverlapped=butWentOut.Parent!.Controls.Cast<Control>().Where(x => x.Visible && x!=butWentOut && x!=butDidNotGoOut
					&& (x.Bounds.IntersectsWith(butWentOut.Bounds) || x.Bounds.IntersectsWith(butDidNotGoOut.Bounds))).ToList();
				Assert.AreEqual("",string.Join(", ",listOverlapped.Select(x => x.Name)));
				Assert.IsFalse(butWentOut.Bounds.IntersectsWith(butDidNotGoOut.Bounds));
				Control textNote=AccessRig.Get<Control>(form,"textNote");
				textNote.Text="Typed before the answer";
				AccessRig.Call(form,"LegacySend_Settle",false);
				WaitFor(() => !butWentOut.Visible && !labelDeliveryState.Visible,"the row is gone");
				Assert.AreEqual("Typed before the answer",textNote.Text);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join("\r\n---\r\n",listMessages));
			StringAssert.StartsWith(listMessages[1],"Changes will be lost.","The window is closed, and what was typed is still a change of it.");
			StringAssert.EndsWith(_api.ListSettled.Single()," NotSent "+claim.ClaimNum);
		}

		[TestMethod]
		public void EditClaim_WithTheSettingOff_HasNoMoreControls() {
			Claim claim=NewClaim("Unknown");
			BeginUnknown(claim);
			_api.CountCalls=0;
			InWindow(() => MakeEditClaim(claim),form => {
				Application.DoEvents();
				Assert.IsNull(AccessRig.Get<Control>(form,"_butWentOut"));
				Assert.IsNull(AccessRig.Get<Control>(form,"_butDidNotGoOut"));
				Assert.IsFalse(AccessRig.Get<Label>(form,"labelDeliveryState").Visible);
			});
			Assert.AreEqual(0,_api.CountCalls);
		}
		#endregion Edit Claim

		#region Clearinghouses
		private static void SetSendingOnlyRow(string? value) {
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+ClaimsLegacySetting.KEY_SENDING_ONLY+"'");
			if(value!=null) {
				DataCore.NonQ("INSERT INTO forksetting (SettingKey,SettingValue) VALUES('"+ClaimsLegacySetting.KEY_SENDING_ONLY+"','"+value+"')");
			}
			ForkSettings.GetTableFromCache(true);
		}

		///<summary>The line is longer once the setting is for sending only: whole, and the group and the window grow for it; before that nothing moves.</summary>
		[TestMethod]
		public void Clearinghouses_TheSettingsLine() {
			Dictionary<string,int> dictHeights=new Dictionary<string,int>();
			try {
				foreach(string row in new[] { "","1" }) {
					SetSendingOnlyRow(row=="" ? null : row);
					InWindow(() => new FormClearinghouses(),form => {
						if(AccessRig.Get<Control>(form,"_groupClaims")==null) {//Load makes it only on a computer with the API's address
							AccessRig.Call(form,"MakeGroupClaims");
						}
						Control groupClaims=AccessRig.Get<Control>(form,"_groupClaims");
						Label labelHelp=groupClaims.Controls.OfType<Label>().Single(x => x.Text==ClaimsLegacySetting.GetTextLegacyHelp(row=="1"));
						Assert.IsTrue(TextRenderer.MeasureText(labelHelp.Text,labelHelp.Font,new Size(labelHelp.Width,0),TextFormatFlags.WordBreak).Height<=labelHelp.Height,"The line is cut.");
						Assert.IsTrue(labelHelp.Bottom<=groupClaims.Height);
						dictHeights[row]=groupClaims.Height;
					});
				}
			}
			finally {
				SetSendingOnlyRow(null);
			}
			Assert.IsTrue(dictHeights["1"]>dictHeights[""]);
		}

		///<summary>Open PMS is not certified by the Canadian Dental Association (owner, 2027-01-01): said once when a connection to Canada's claim networks is switched on, in Edit Clearinghouse and with Default Dental, and
		///not again. The software number of the practice's network is typed in there, and is kept as ISA08.</summary>
		[TestMethod]
		public void Clearinghouses_AConnectionToCanadasNetworks_SaysOnceToAskTheNetwork() {
			long clearinghouseNumDefault=PrefC.GetLong(PrefName.ClearinghouseDefaultDent);
			Clearinghouse clearinghouse=new Clearinghouse { Description=AccessRig.NewName("Synthetic "),Eformat=ElectronicClaimFormat.Canadian,CommBridge=EclaimsCommBridge.None };
			Clearinghouses.Insert(clearinghouse);
			Clearinghouses.RefreshCache();
			int Count(List<string> listMessages) => listMessages.Count(x => x==CdaCertification.TextNotCertified);
			List<string> Save(string number) {
				List<string> listMessages=AccessRig.Run(() => Assert.IsTrue(FormClearinghouses.ShowEditForHq(clearinghouse.ClearinghouseNum,0)),null,form => {
					if(form is FormClearinghouseEdit formClearinghouseEdit) {
						AccessRig.Get<OpenPmsDental.UI.ComboBox>(formClearinghouseEdit,"comboCommBridge").SetSelectedEnum(EclaimsCommBridge.ITRANS2);
						AccessRig.Call(formClearinghouseEdit,"comboCommBridge_SelectionChangeCommitted");
						Assert.IsTrue(AccessRig.Get<Control>(formClearinghouseEdit,"_textSoftwareNumber").Visible);
						Assert.IsTrue(AccessRig.Get<Control>(formClearinghouseEdit,"_labelNotCertified").Visible);
						AccessRig.Get<Control>(formClearinghouseEdit,"_textSoftwareNumber").Text=number;
						AccessRig.Call(formClearinghouseEdit,"butSave_Click");
					}
				});
				Clearinghouses.RefreshCache();
				return listMessages;
			}
			string GetStored() => AccessRig.Value("clearinghouse","CONCAT(CommBridge,' ',COALESCE(ISA08,''))","ClearinghouseNum",clearinghouse.ClearinghouseNum);
			List<string> MakeDefault() => InWindow(() => new FormClearinghouses(),form => {
				GridOD gridMain=AccessRig.Get<GridOD>(form,"gridMain");
				gridMain.SetSelected(gridMain.ListGridRows.FindIndex(x => ((Clearinghouse[])x.Tag)[0].ClearinghouseNum==clearinghouse.ClearinghouseNum),true);
				AccessRig.Call(form,"butDefaultDental_Click");
			});
			try {
				List<string> listMessages=Save("OD");
				CollectionAssert.Contains(listMessages,CdaCertification.TextSoftwareNumberInvalid);
				Assert.AreEqual((0,(int)EclaimsCommBridge.None+" "),(Count(listMessages),GetStored()),"Not saved.");
				Assert.AreEqual(1,Count(Save("Z9x")));
				Assert.AreEqual((int)EclaimsCommBridge.ITRANS2+" Z9x",GetStored());
				Assert.AreEqual(0,Count(Save("Z9y")),"It is on.");
				Assert.AreEqual((int)EclaimsCommBridge.ITRANS2+" Z9y",GetStored());
				Assert.AreEqual(1,Count(MakeDefault()));
				Assert.AreEqual(clearinghouse.ClearinghouseNum,PrefC.GetLong(PrefName.ClearinghouseDefaultDent));
				Assert.AreEqual(0,Count(MakeDefault()),"It is the default.");
			}
			finally {
				Prefs.UpdateLong(PrefName.ClearinghouseDefaultDent,clearinghouseNumDefault);
				DataCore.NonQ("DELETE FROM clearinghouse WHERE ClearinghouseNum="+POut.Long(clearinghouse.ClearinghouseNum));
				Clearinghouses.RefreshCache();
			}
		}
		#endregion Clearinghouses
	}
}
