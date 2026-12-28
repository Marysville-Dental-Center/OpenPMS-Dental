// Claims to Send with clinics (docs/specs/held-claims.md, section 2): the window itself in each of its four lists, over a scratch database and the fake
// OpenPMS API, for a user who is limited to certain clinics, for one who is not, and with clinics off. Opened off the screen; nothing is sent or
// printed. Synthetic rows only. Inconclusive without a local MariaDB.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using Claim=OpenPmsDentalBusiness.Claim;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimsToSendClinicsWindowTests {
		private const int HELD=0;
		private const int MAIL=1;
		private const int FAILED=2;
		private const int SEAT=3;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _userNumLimited;
		private static long _userNumOther;
		///<summary>The claims: of the limited user's clinic, of another one, of the user's hidden one, of none, and one that is no longer there.</summary>
		private static readonly Dictionary<string,long> _dictClaimNums=new Dictionary<string,long>();
		private static readonly Dictionary<string,long> _dictPatNums=new Dictionary<string,long>();
		private static long _clinicNumOwn;
		private static long _clinicNumOther;
		private static long _clinicNumHidden;
		private FakeApiServer _fakeApiServer=null!;
		private FakeClearinghouseApi _fake=null!;
		private ApiTransport _apiTransport=null!;
		private ApiSession _apiSession=null!;

		#region Setup
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=System.IO.Directory.CreateTempSubdirectory("OpmsClaimsToSend").FullName;
			LocalWindowSizes.PathOverride=System.IO.Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			_clinicNumOwn=OpenPmsDentalBusiness.Crud.ClinicCrud.Insert(new Clinic { Abbr="East",Description="East" });
			_clinicNumOther=OpenPmsDentalBusiness.Crud.ClinicCrud.Insert(new Clinic { Abbr="West",Description="West" });
			_clinicNumHidden=OpenPmsDentalBusiness.Crud.ClinicCrud.Insert(new Clinic { Abbr="Closed",Description="Closed",IsHidden=true });
			_userNumLimited=OpenPmsDentalBusiness.Crud.UserodCrud.Insert(new Userod { UserName="ClaimsToSendEast",ClinicIsRestricted=true,ClinicNum=_clinicNumOwn });
			_userNumOther=OpenPmsDentalBusiness.Crud.UserodCrud.Insert(new Userod { UserName="ClaimsToSendAll",ClinicNum=_clinicNumOwn });
			foreach(long clinicNum in new[] { _clinicNumOwn,_clinicNumHidden }) {
				OpenPmsDentalBusiness.Crud.UserClinicCrud.Insert(new UserClinic(clinicNum,_userNumLimited));
			}
			long carrierNum=OpenPmsDentalBusiness.Crud.CarrierCrud.Insert(new Carrier { CarrierName="Example Mutual" });
			long planNum=OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(new InsPlan { CarrierNum=carrierNum });
			foreach((string name,long clinicNum) in new[] { ("Own",_clinicNumOwn),("Other",_clinicNumOther),("Hidden",_clinicNumHidden),("None",0) }) {
				_dictPatNums[name]=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(new Patient { LName=name,FName="Sample",PatStatus=PatientStatus.Patient });
				_dictClaimNums[name]=OpenPmsDentalBusiness.Crud.ClaimCrud.Insert(new Claim { PatNum=_dictPatNums[name],PlanNum=planNum,ClinicNum=clinicNum,ClaimStatus="S",
					ClaimType="P" });
			}
			_dictPatNums["Gone"]=_dictPatNums["None"];
			_dictClaimNums["Gone"]=_dictClaimNums.Values.Max()+1000;
			Cache.Refresh(InvalidType.AllLocal);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				System.IO.Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			_fakeApiServer=ApiTestKit.StartServer();
			_fake=new FakeClearinghouseApi();
			_fakeApiServer.Clearinghouse=_fake;
			_fakeApiServer.Claims=new FakeClaimsApi();
			_apiTransport=ApiTestKit.CreateTransport(_fakeApiServer.Address,new List<string>());
			_apiSession=ApiSession.Open(_apiTransport,TimeProvider.System,7,ApiAuthMethod.Password,"EXAMPLE-WS1",null);
			ApiClaims.FuncGetSessionOverride=() => _apiSession;
			ApiClaims.FuncIsSeatDateServedOverride=() => true;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			List<ClaimSeatHoldListItem> listItems=new List<ClaimSeatHoldListItem>();
			int num=0;
			foreach(string name in new[] { "Own","Other","Hidden","None","Gone" }) {
				num++;
				foreach((int start,string state) in new[] { (0,ClearinghouseApiClient.StateHeld),(20,ClearinghouseApiClient.StateFailed) }) {
					ClearinghouseDelivery clearinghouseDelivery=FakeClearinghouseApi.MakeDelivery(start+num,state,"The payer's site was down.");
					clearinghouseDelivery.ClaimNum=_dictClaimNums[name];
					clearinghouseDelivery.PatNum=_dictPatNums[name];
					_fake.ListDeliveries.Add(clearinghouseDelivery);
				}
				ClearinghouseMailing clearinghouseMailing=FakeClearinghouseApi.MakeMailing(num);
				clearinghouseMailing.ClaimNum=_dictClaimNums[name];
				clearinghouseMailing.PatNum=_dictPatNums[name];
				_fake.ListMailings.Add(clearinghouseMailing);
				listItems.Add(new ClaimSeatHoldListItem { ClaimNum=_dictClaimNums[name],PatNum=_dictPatNums[name],
					ClinicNum=name=="Own" ? _clinicNumOwn : name=="Hidden" ? _clinicNumHidden : name=="None" ? 0 : (long?)null,
					Hold=new ClaimSeatHold { HoldNum=num,State=ApiClaims.SeatHoldWaiting,PrepDate=new DateOnly(2026,12,1),SeatCodes=new List<string> { "D2740" } } });
			}
			_fakeApiServer.Claims.AnswerJson("listClaimSeatHolds",new ClaimSeatHoldList { Items=listItems });
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiClaims.FuncGetSessionOverride=null;
			ApiClaims.FuncIsSeatDateServedOverride=null;
			_apiTransport?.Dispose();
			_fakeApiServer?.Dispose();
		}

		///<summary>Opens the window as staff do, off the screen, for the user, and lets the test look at it. The texts of the message boxes.</summary>
		private List<string> InWindow(long userNum,Action<FormClaimsHeld> actionBefore,Action<FormClaimsHeld> action,bool hasClinics=true) {
			ClearinghouseApiClient clearinghouseApiClient=new ClearinghouseApiClient(() => _apiSession);
			Exception? exception=null;
			List<string> listMessages=WindowRig.Run(() => {
				ScratchDb.Connect(_dbName);
				Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,!hasClinics);
				Cache.Refresh(InvalidType.Prefs);
				Security.CurUser=Userods.GetFirstOrDefault(x => x.UserNum==userNum);
				using FormClaimsHeld formClaimsHeld=new FormClaimsHeld();
				WindowRig.Set(formClaimsHeld,"_clearinghouseApiClient",clearinghouseApiClient);
				formClaimsHeld.StartPosition=FormStartPosition.Manual;
				formClaimsHeld.Location=new Point(-6000,0);
				formClaimsHeld.ShowInTaskbar=false;
				actionBefore(formClaimsHeld);
				formClaimsHeld.ShowDialog();
			},form => {
				if(!(form is FormClaimsHeld formClaimsHeld)) {
					return false;
				}
				void Look() {
					try {
						action(formClaimsHeld);
					}
					catch(Exception ex) {
						exception=ex;
					}
					formClaimsHeld.Close();
				}
				//Its Load reads behind a progress window, whose messages come here too: nothing is chosen in the grid before the window has been shown.
				if(formClaimsHeld.HasShown) {
					formClaimsHeld.BeginInvoke((Action)Look);
				}
				else {
					formClaimsHeld.Shown+=(sender,e) => formClaimsHeld.BeginInvoke((Action)Look);
				}
				return true;
			});
			if(exception!=null) {
				throw new AssertFailedException(exception.Message,exception);
			}
			return listMessages;
		}

		private static long GetClaimNum(object? tag) {
			return tag switch { HeldClaimRow heldClaimRow => heldClaimRow.ClaimNum,MailingRow mailingRow => mailingRow.ClaimNum,SeatHoldRow seatHoldRow => seatHoldRow.ClaimNum,_ => -1 };
		}

		///<summary>Whose claims the grid shows, by the tests' names of them.</summary>
		private static string GetShown(FormClaimsHeld formClaimsHeld) {
			List<long> listClaimNums=WindowRig.Get<GridOD>(formClaimsHeld,"gridMain").ListGridRows.Select(x => GetClaimNum(x.Tag)).ToList();
			Assert.AreEqual(listClaimNums.Count,listClaimNums.Distinct().Count());
			return string.Join(" ",_dictClaimNums.Where(x => listClaimNums.Contains(x.Value)).Select(x => x.Key));
		}

		private static void Show(FormClaimsHeld formClaimsHeld,int index) {
			WindowRig.Get<OpenPmsDental.UI.ComboBox>(formClaimsHeld,"comboShow").SelectedIndex=index;
			WindowRig.Call(formClaimsHeld,"RefreshRows");
		}

		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic;

		///<summary>What the window does on an event: the read off its thread, with what the window has, then the rows applied.</summary>
		private static void ReadOnEvent(FormClaimsHeld formClaimsHeld,int index) {
			object? claimsToSendRead=typeof(FormClaimsHeld).GetMethod("ReadForEvent",FLAGS)!.Invoke(null,new object?[] { WindowRig.Get<ClearinghouseApiClient>(formClaimsHeld,"_clearinghouseApiClient"),
				formClaimsHeld.ClinicNum,WindowRig.Get<ClaimsToSendClinics>(formClaimsHeld,"_claimsToSendClinics"),index });
			Assert.IsNotNull(claimsToSendRead);
			typeof(FormClaimsHeld).GetMethod("ApplyEventRead",FLAGS)!.Invoke(formClaimsHeld,new object?[] { index,claimsToSendRead });
		}

		private static bool IsMessageOther(string text) {
			return text.Contains(OpenPmsApiClaimsToSend.MessageOtherClinic);
		}
		#endregion Setup

		#region Each list
		private void CheckList(int index,bool isReadOnEvents) {
			const string everything="Own Other Hidden None Gone";
			foreach((long userNum,bool hasClinics,string expected) in new[] { (_userNumLimited,true,"Own None"),(_userNumOther,true,everything),(_userNumLimited,false,everything),
				(_userNumOther,false,everything) })
			{
				InWindow(userNum,x => { },formClaimsHeld => {
					Show(formClaimsHeld,index);
					Assert.AreEqual(expected,GetShown(formClaimsHeld));
					if(!isReadOnEvents) {
						return;
					}
					ReadOnEvent(formClaimsHeld,index);
					Assert.AreEqual(expected,GetShown(formClaimsHeld),"Read again on an event.");
				},hasClinics);
			}
		}

		[TestMethod]
		public void Held_AsInsuranceClaims() {
			CheckList(HELD,isReadOnEvents:true);
		}

		[TestMethod]
		public void ToMail_AsInsuranceClaims_AndPrintTakesWhatIsShown() {
			CheckList(MAIL,isReadOnEvents:true);
			InWindow(_userNumLimited,x => { },formClaimsHeld => {
				Show(formClaimsHeld,MAIL);
				List<MailingRow> listRows=WindowRig.Get<List<MailingRow>>(formClaimsHeld,"_listMailingRows");
				CollectionAssert.AreEqual(new long[] { 1,4 },OpenPmsApiClaimsToSend.GetMailingNumsToPrint(listRows,new List<MailingRow>()),"Print with nothing selected.");
			});
		}

		[TestMethod]
		public void Failed_AsInsuranceClaims() {
			CheckList(FAILED,isReadOnEvents:true);
		}

		[TestMethod]
		public void WaitingForSeat_AsInsuranceClaims() {
			CheckList(SEAT,isReadOnEvents:false);
		}
		#endregion Each list

		#region Opened by an alert
		[TestMethod]
		public void OpenedOnAClaimOfAnotherClinic_SaysSo() {
			foreach(long deliveryNum in new long[] { 2,22 }) {//Held, then Failed
				List<string> listMessages=InWindow(_userNumLimited,x => x.DeliveryNumShown=deliveryNum,formClaimsHeld => Assert.AreEqual("Own None",GetShown(formClaimsHeld)));
				Assert.AreEqual(1,listMessages.Count(IsMessageOther),deliveryNum+": "+string.Join(" | ",listMessages));
				Assert.IsFalse(listMessages.Any(x => x.Contains(OpenPmsApiClaimsToSend.MessageDeliveryNotWaiting)));
			}
			List<string> listMessagesMail=InWindow(_userNumLimited,x => { x.ViewStart=ClaimsToSendView.ToMail; x.MailingNumShown=2; },
				formClaimsHeld => Assert.AreEqual("Own None",GetShown(formClaimsHeld)));
			Assert.AreEqual(1,listMessagesMail.Count(IsMessageOther),string.Join(" | ",listMessagesMail));
		}

		[TestMethod]
		[DataRow(0)]
		[DataRow(400)]
		public void OpenedOnAClaimShown_OrOneThatWaitsNoMore_AsBefore(int msDelay) {
			_fake.DeliveriesDelayMs=msDelay;
			foreach((long userNum,long deliveryNum) in new[] { (_userNumLimited,1L),(_userNumLimited,21L),(_userNumOther,2L),(_userNumOther,22L) }) {
				List<string> listMessages=InWindow(userNum,x => x.DeliveryNumShown=deliveryNum,formClaimsHeld => {
					GridOD gridMain=WindowRig.Get<GridOD>(formClaimsHeld,"gridMain");
					Assert.AreEqual(deliveryNum,((HeldClaimRow)gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag).DeliveryNum);
				});
				Assert.IsFalse(listMessages.Any(IsMessageOther));
			}
			List<string> listMessagesGone=InWindow(_userNumLimited,x => x.DeliveryNumShown=99,x => { });
			Assert.IsTrue(listMessagesGone.Any(x => x.Contains(OpenPmsApiClaimsToSend.MessageDeliveryNotWaiting)),string.Join(" | ",listMessagesGone));
			Assert.IsFalse(listMessagesGone.Any(IsMessageOther));
		}
		#endregion Opened by an alert
	}
}
