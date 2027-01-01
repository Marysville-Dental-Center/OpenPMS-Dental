// Edit Email Address over the stand-in API: a sign-in stores the address first, and what the OpenPMS API turned off is a change when it is turned on again. With the practice of the Email Inbox's tests.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class TasksMailWindowTests {
		///<summary>Edit Email Address far off the screen, with the mailbox signed in to Gmail. Returns what the message boxes said.</summary>
		private List<string> InEditAddress(Action<FormEmailAddressEdit,JsonObject> action) {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Server.FuncRaw=null;
			_kit.Server.Email=_emailApi;
			ApiSession apiSession=ApiRows.FuncGetSessionOverride!();
			ApiEmail.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Email;
			B.EmailAddress emailAddress=B.EmailAddresses.GetFirstOrDefault(x => x.EmailUsername==MAILBOX);
			emailAddress.AuthenticationType=B.OAuthType.Google;
			emailAddress.DownloadInbox=true;
			emailAddress.Pop3ServerIncoming="pop.gmail.com";
			JsonObject stored=new JsonObject { ["EmailAddressNum"]=emailAddress.EmailAddressNum,["EmailUsername"]=MAILBOX,["SenderAddress"]=MAILBOX,["SMTPserver"]=emailAddress.SMTPserver,
				["ServerPort"]=emailAddress.ServerPort,["UseSSL"]=emailAddress.UseSSL,["Pop3ServerIncoming"]="pop.gmail.com",["ServerPortIncoming"]=0,["UserNum"]=null,["DownloadInbox"]=true,["QueryString"]="",
				["AuthenticationType"]="Google",["CredentialState"]="SignedIn" };
			_emailApi.DictSetup["emailaddresses/"+emailAddress.EmailAddressNum]=stored;
			try {
				return WindowRig.Run(() => {
					using FormEmailAddressEdit formEmailAddressEdit=new FormEmailAddressEdit(emailAddress);
					formEmailAddressEdit.StartPosition=FormStartPosition.Manual;
					formEmailAddressEdit.Location=new Point(-9000,0);
					formEmailAddressEdit.ShowInTaskbar=false;
					formEmailAddressEdit.Show();
					action(formEmailAddressEdit,stored);
				});
			}
			finally {
				ApiEmail.FuncGetSessionOverride=null;
			}
		}

		///<summary>Without read access the OpenPMS API turns the download off. The window did not know, so ticking the box again and Save sent nothing, and no mail came.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void EditAddress_ReadAccessNotGranted_TheDownloadTickedAgain_IsStored_AfterTheSignInAndNotBefore() {
			List<string> listMessages=InEditAddress((form,stored) => {
				List<string> takeBodies() {
					List<string> listBodies=_emailApi.ListBodies.Where(x => x.request.StartsWith("PUT ",StringComparison.Ordinal)).Select(x => x.body).ToList();
					_emailApi.ListBodies.Clear();
					return listBodies;
				}
				object? call(string method,params object[] arrayArgs) => form.GetType().GetMethod(method,FLAGS)!.Invoke(form,arrayArgs);
				Func<bool> getIsTicked=() => (bool)WindowRig.Get<object>(form,"checkDownloadGmail").GetType().GetProperty("Checked")!.GetValue(WindowRig.Get<object>(form,"checkDownloadGmail"))!;
				Assert.IsTrue(getIsTicked());
				Assert.IsFalse(form.IsStored);
				stored["DownloadInbox"]=false;//as the API does it
				call("TakeSignedIn",B.OAuthType.Google,true,new EmailSignIn { Status=EmailSignInFlow.StatusSignedIn,ReadAccessGranted=false });
				Assert.IsFalse(getIsTicked());
				WindowRig.Set(form,"_isReadGrantedThisSession",true);//no question about another sign-in
				WindowRig.Get<object>(form,"checkDownloadGmail").GetType().GetProperty("Checked")!.SetValue(WindowRig.Get<object>(form,"checkDownloadGmail"),true);
				takeBodies();
				Assert.IsTrue((bool)call("SaveAddress",true)!);
				Assert.AreEqual(0,takeBodies().Count(x => x.Contains("DownloadInbox")),"The API refuses it before the sign-in has granted the read access.");
				Assert.IsTrue(form.IsStored,"The list behind has to be read again, also after a Cancel.");
				Assert.IsTrue((bool)call("SaveAddress",false)!);
				StringAssert.Contains(takeBodies().Single(),"\"DownloadInbox\":true");
				Assert.IsTrue((bool)stored["DownloadInbox"]!);
				form.Close();
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			StringAssert.Contains(listMessages[0],"Read access was not granted");
		}

		///<summary>Electronic Billing, an account stored before another is refused: it is told, and an API that is away then makes no second error.</summary>
		[TestMethod]
		[Timeout(300000)]
		public void ElectronicBilling_OneAccountRefused_TheOneStoredBeforeIsTold_AndNoSecondErrorComes() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Server.FuncRaw=null;
			FakeStatementsApi fakeStatementsApi=new FakeStatementsApi();
			_kit.Server.Statements=fakeStatementsApi;
			ApiSession apiSession=ApiRows.FuncGetSessionOverride!();
			ApiStatements.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Statements;
			ChangedElsewhereL.FuncAskOverride=x => false;
			List<B.InvalidType> listTold=new List<B.InvalidType>();
			EventHandler<ValidEventArgs> eventHandler=(sender,e) => {
				listTold.AddRange(e.ITypes);
				throw new ApiException(ApiOperations.ListEbills.OperationId,0,"no_answer","","No answer.");
			};
			DataValid.EventInvalid+=eventHandler;
			try {
				List<B.Ebill> listOld=new List<B.Ebill>();
				List<B.Ebill> listNew=new List<B.Ebill> { new B.Ebill { ClinicNum=3,ClientAcctNumber="ACCT-3" } };
				Assert.IsTrue(B.Ebills.Sync(listNew,listOld));
				fakeStatementsApi.DictEbills[listNew[0].EbillNum].ClientAcctNumber="ACCT-9";//by somebody else
				listNew[0].ClientAcctNumber="ACCT-33";
				listNew.Insert(0,new B.Ebill { ClinicNum=4,ClientAcctNumber="ACCT-4" });
				WindowRig.Run(() => {
					using FormEbillSetup formEbillSetup=new FormEbillSetup();
					WindowRig.Set(formEbillSetup,"_listEbills",listNew);
					WindowRig.Set(formEbillSetup,"_listEbillsOld",listOld);
					Assert.IsFalse((bool)typeof(FormEbillSetup).GetMethod("SaveEbillsThroughApi",FLAGS)!.Invoke(formEbillSetup,null)!);
				});
				Assert.AreEqual(2,fakeStatementsApi.DictEbills.Count);
				CollectionAssert.AreEqual(new[] { B.InvalidType.Ebills },listTold);
			}
			finally {
				DataValid.EventInvalid-=eventHandler;
				ChangedElsewhereL.FuncAskOverride=null;
				ApiStatements.FuncGetSessionOverride=null;
			}
		}
	}
}
