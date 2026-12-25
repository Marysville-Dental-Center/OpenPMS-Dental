// MAY-BE-WITH-PAYER (docs/port-notes/MAY-BE-WITH-PAYER.md): the windows' side: the API's question about a claim that may be with the payer, the default button of a question the
// program does not know, and that every way to send or print a claim asks first (in the source: the windows themselves need the program).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;

namespace ODOPTSTests {
	[TestClass]
	public class MayBeWithPayerWindowTests {
		private readonly List<(string text,MessageBoxButtons buttons,string labels,MessageBoxDefaultButton defaultButton)> _listShown
			=new List<(string,MessageBoxButtons,string,MessageBoxDefaultButton)>();
		private DialogResult _dialogResult;

		[TestInitialize]
		public void TestInitialize() {
			ClaimsApiQuestionL.FuncShowOverride=(text,buttons,labels,defaultButton) => {
				_listShown.Add((text,buttons,string.Join("|",labels??Array.Empty<string>()),defaultButton));
				return _dialogResult;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			ClaimsApiQuestionL.FuncShowOverride=null;
		}

		private static ApiQuestion Question(string code,string choices="Yes,No",params long[] arrayClaimNums) {
			return new ApiQuestion(code,"Synthetic question?",choices.Split(',').Select(x => (x,x)).ToList(),arrayClaimNums);
		}

		private const string LabelNo="Don't send it now";
		private const string LabelYes="Send it anyway: the payer does not have it";

		[TestMethod]
		public void TheApisQuestion_InItsWords_NoAsTheDefault_AndNoSendsNothing() {
			ApiQuestion apiQuestion=new ApiQuestion("may_be_with_payer","Synthetic question?",new List<(string,string)> { (LabelNo,"No"),(LabelYes,"Yes") },new long[] { 41 });
			_dialogResult=DialogResult.Yes;
			Assert.AreEqual("Yes",ClaimsApiQuestionL.Ask(apiQuestion));
			Assert.AreEqual(("Synthetic question?",MessageBoxButtons.YesNo,LabelYes+"|"+LabelNo,MessageBoxDefaultButton.Button2),_listShown.Single());
			_dialogResult=DialogResult.No;
			Assert.IsNull(ClaimsApiQuestionL.Ask(apiQuestion));
			Assert.IsNull(ClaimsApiQuestionL.Ask(Question("may_be_with_payer","Ok,No",41)),"No Yes among the choices.");
			Assert.AreEqual(2,_listShown.Count);
		}

		[TestMethod]
		public void TheBox_HasTheQuestionsOwnWordsOnItsButtons() {
			UiMessageBoxRequest request=new UiMessageBoxRequest("Synthetic question?","",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2,
				new[] { LabelYes,LabelNo });
			Assert.AreEqual(LabelYes+"|"+LabelNo+"|butNo|True",LayOutBox(request),"Each label whole on its button.");
			StringAssert.Contains(UiMessageBoxLayout.GetCopyText("","Synthetic question?",MessageBoxButtons.YesNo,new[] { LabelYes,LabelNo }),LabelYes+"   "+LabelNo);
			Assert.ThrowsExactly<ArgumentException>(() => new UiMessageBoxRequest("","",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button1,new[] { LabelYes }));
		}

		///<summary>The box laid out on an STA thread, not shown: its buttons' words, the default one, and whether every word fits.</summary>
		private static string LayOutBox(UiMessageBoxRequest request) {
			string shown="";
			AccessRig.Run(() => {
				using FormUiMessageBox formUiMessageBox=new FormUiMessageBox(request);
				formUiMessageBox.LayOut();
				bool isFit=formUiMessageBox.Buttons.All(x => TextRenderer.MeasureText(x.Text,x.Font).Width<=x.Width && x.Right<=formUiMessageBox.ClientSize.Width);
				shown=string.Join("|",formUiMessageBox.Buttons.Select(x => x.Text))+"|"+formUiMessageBox.ButtonDefault.Name+"|"+isFit;
			});
			return shown;
		}

		[TestMethod]
		public void AQuestionNobodyKnows_IsNoPlaceForEnter() {
			_dialogResult=DialogResult.No;
			foreach((string choices,MessageBoxButtons buttons) in new[] { ("Yes,No",MessageBoxButtons.YesNo),("Yes,No,Cancel",MessageBoxButtons.YesNoCancel),("OK,Cancel",MessageBoxButtons.OKCancel) }) {
				_listShown.Clear();
				ClaimsApiQuestionL.Ask(Question("something_new",choices));
				Assert.AreEqual(("Synthetic question?",buttons,"",MessageBoxDefaultButton.Button2),_listShown.Single(),choices);
				_listShown.Clear();
				ClaimsApiQuestionL.Ask(Question("zero_fee_procedures",choices));
				Assert.AreEqual(MessageBoxDefaultButton.Button1,_listShown.Single().defaultButton,"As the program's own window.");
			}
		}

		private static string Method(string source,string start) {
			int index=source.IndexOf(start,StringComparison.Ordinal);
			Assert.IsTrue(index>=0,"Not found: "+start);
			return source.Substring(index,source.IndexOf("\n\t\t}\n",index,StringComparison.Ordinal)-index);
		}

		[TestMethod]
		public void EveryWayToSendOrPrintAClaim_AsksFirst() {
			foreach((string file,string method,string goes) in new[] {
				("Logic/ClaimL.cs","internal static List<ClaimSendQueueItem> SendClaimSendQueueItems(","Eclaims.SendBatch("),//Insurance Claims (one, some, all, another clearinghouse), the next insurance's claims
				("Logic/ClaimL.cs","public static void PrintClaimsChosenByQuestion(","PrintImmediate("),
				("Logic/ClaimL.cs","public static void PromptForPrimaryOrSecondaryClaim(","PrintImmediate("),
				("Forms/FormClaimEdit.cs","private void SendClaim()","Eclaims.SendBatch("),//Send, Resend, Send Now
				("Forms/FormClaimEdit.cs","private void SendClaim()","ResendClaimRouted("),
				("Forms/FormClaimEdit.cs","private void SendClaim()","SendClaimCanadian("),
				("Forms/FormClaimEdit.cs","private void ButPrint_Click(","PrintImmediate("),
				("Forms/FormClaimPrint.cs","private void butPrint_Click(","PrintClaim()"),//Preview, from both windows
				("Forms/FormClaimsSend.cs","private void toolBarButPrint_Click(","PrintImmediate("),
			}) {
				string body=Method(File.ReadAllText(Path.Combine(FindRepoRoot(),"OpenPmsDental",file.Replace('/',Path.DirectorySeparatorChar))).Replace("\r\n","\n"),method);
				int indexAsk=body.IndexOf("ConfirmMayBeWithPayer(",StringComparison.Ordinal);
				int indexGoes=body.IndexOf(goes,StringComparison.Ordinal);
				Assert.IsTrue(indexAsk>=0 && indexGoes>indexAsk,method+" "+goes);
			}
			string predet=File.ReadAllText(Path.Combine(FindRepoRoot(),"OpenPmsDentalBusiness","Data Interface","PredetPreAuths.cs")).Replace("\r\n","\n");
			string send=Method(predet,"public static PredetCheck Send(long claimNum)");
			int indexMayBeWithPayer=send.IndexOf("GetMayBeWithPayer(claimNum)",StringComparison.Ordinal);
			Assert.IsTrue(indexMayBeWithPayer>=0 && send.IndexOf("SendChecked(",StringComparison.Ordinal)>indexMayBeWithPayer && !send.Contains("SendBatch(",StringComparison.Ordinal),"The program by itself does not send it at all.");
			Assert.AreEqual(2,predet.Split("SendChecked(").Length-1,"Only Send, after its checks.");
			StringAssert.Contains(Method(predet,"internal static PredetCheck SendChecked("),"Eclaims.Eclaims.SendBatch(");
			string delivery=File.ReadAllText(Path.Combine(FindRepoRoot(),"OpenPmsDental","Forms","FormClaimEdit.Delivery.cs")).Replace("\r\n","\n");
			StringAssert.Contains(Method(delivery,"private DialogResult Delivery_Ask("),"isWarning ? MessageBoxDefaultButton.Button2");
			Assert.AreEqual(2,delivery.Split("OpenPmsApiClaimDelivery.IsWarned(_claimDeliveryState)").Length-1,"Send Later and Send Now.");
		}

		private static string FindRepoRoot() {
			DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);
			while(directoryInfo!=null && !Directory.Exists(Path.Combine(directoryInfo.FullName,"db","migrations"))) {
				directoryInfo=directoryInfo.Parent;
			}
			return directoryInfo?.FullName??throw new InvalidOperationException("The repository root was not found.");
		}
	}
}
