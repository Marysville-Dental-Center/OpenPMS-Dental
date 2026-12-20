// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): Attachments for the Claim, built and filled with the gallery's fictional
// data, never shown; no database, no API. The provider sees the API's suggestions ticked and Complete offered; anyone else sees Complete not
// offered and who completes; ticking a picture marks the procedure changed and keeps a chosen picture the picker does not show.
// PROC-ATTACH-UX (docs/specs/procedure-attachments-flow.md): a crown and its build-up on tooth 3 share one row (the prophylaxis that needs nothing
// is not listed), with the title line, the headers naming the row and what the payers need with what is chosen on screen; a tick or a narrative
// is written to both; Separately for each procedure splits the row and joins it again; a draft that differs starts apart; no X-ray to suggest
// says so; the narrative box is the program's text box with the Claim phrases.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ProcedureAttachmentsWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static T Get<T>(Form form,string name) {
			return (T)(form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name));
		}

		private static void Check(long userProvNum,Action<FormProcedureAttachments,ProcedureAttachmentsWindowData> actionCheck,
			Func<ProcedureAttachmentsWindowData>? funcData=null)
		{
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using FormProcedureAttachments form=new FormProcedureAttachments();
				ProcedureAttachmentsWindowData data=(funcData??ProcedureAttachmentsGallery.MakeData)();
				ProcedureAttachmentsGallery.Fill(form,data,userProvNum);
				actionCheck(form,data);
			});
		}

		private static List<long> GetTicked(Form form) {
			return Get<ThumbnailPicker>(form,"thumbnailPicker").GetSelected().Select(x => ((Document)x.Tag!).DocNum).OrderBy(x => x).ToList();
		}

		private static void Invoke(Form form,string method,params object[] arrayArgs) {
			form.GetType().GetMethod(method,FLAGS)!.Invoke(form,arrayArgs);
		}

		private static void Untick(Form form,long docNum) {
			ThumbnailPicker thumbnailPicker=Get<ThumbnailPicker>(form,"thumbnailPicker");
			thumbnailPicker.Select(thumbnailPicker.ListTiles.First(x => ((Document)x.Tag!).DocNum==docNum),isControl:true,isShift:false);
		}

		[TestMethod]
		public void Provider_SeesTheSharedRow_TheSuggestionsTicked_AndComplete() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				GridOD gridProcs=Get<GridOD>(form,"gridProcs");
				Assert.AreEqual(1,gridProcs.ListGridRows.Count,"The crown and its build-up share a row; the prophylaxis needs nothing and is not listed.");
				Assert.AreEqual("D2740, D2950",gridProcs.ListGridRows[0].Cells[1].Text);
				Assert.AreEqual("2 procedures on tooth 3 need pictures or a narrative for the claim",gridProcs.Title);
				CollectionAssert.AreEqual(new long[] { 101,103,106 },GetTicked(form),"The API's suggestions.");
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(form,"butComplete").Enabled);
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(form,"butSaveDraft").Enabled,"The suggestions are not saved yet.");
				string needs=Get<Label>(form,"labelNeeds").Text;
				StringAssert.Contains(needs,"Primary payer: radiographs, a narrative");
				StringAssert.Contains(needs,"Secondary payer: radiographs (recommended: photographs)");
				StringAssert.Contains(needs,"Radiographs: 3 pictures ticked; Narrative: not written yet");
				StringAssert.Contains(needs,"The payers' check runs when you save the draft or complete");
				Assert.IsFalse(needs.Contains("Still missing"),"Not the last saved state while the choice on screen is not saved.");
				Assert.AreEqual("Pictures for D2740, D2950 (tooth 3): 3 ticked",Get<Label>(form,"labelPictures").Text);
				Assert.AreEqual("Narrative for D2740, D2950 (tooth 3), needed by the primary payer",Get<Label>(form,"labelNarrative").Text);
				StringAssert.StartsWith(Get<Label>(form,"labelHint").Text,"Click a picture to tick it");
				Assert.AreEqual("",Get<Control>(form,"textNarrative").Text,"The narrative starts empty: nothing is written for the provider.");
				OpenPmsDental.UI.CheckBox checkSeparately=Get<OpenPmsDental.UI.CheckBox>(form,"checkSeparately");
				Assert.IsTrue(checkSeparately.Enabled);
				Assert.IsFalse(checkSeparately.Checked);
			});
		}

		[TestMethod]
		public void SomeoneElse_IsNotOfferedComplete() {
			Check(0,(form,data) => {
				Assert.IsFalse(Get<OpenPmsDental.UI.Button>(form,"butComplete").Enabled);
				StringAssert.StartsWith(Get<Label>(form,"labelHint").Text,"Only ");
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(form,"butSaveDraft").Enabled,"Anyone may save a draft for the provider.");
			});
		}

		[TestMethod]
		public void TickingAPictureOrTyping_WritesTheSharedChoiceToEachProcedure() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				data.ListEntries[0].ListDocNumsChosen.Add(999);//chosen elsewhere, not a picture the window shows
				data.ListEntries[1].ListDocNumsChosen.Add(999);
				Untick(form,106);
				CollectionAssert.AreEquivalent(new long[] { 101,103,999 },data.ListEntries[0].ListDocNumsChosen);
				CollectionAssert.AreEquivalent(new long[] { 101,103,999 },data.ListEntries[1].ListDocNumsChosen,"The build-up has the crown's choice.");
				Assert.IsTrue(data.ListEntries[0].IsEdited && data.ListEntries[1].IsEdited);
				Assert.AreEqual("Pictures for D2740, D2950 (tooth 3): 3 ticked",Get<Label>(form,"labelPictures").Text);
				Control textNarrative=Get<Control>(form,"textNarrative");
				_=textNarrative.Handle;//a rich text box tells its changes once it has its window, as on screen
				textNarrative.Text="Fictional narrative.\nSecond line.";
				Assert.AreEqual("Fictional narrative.\r\nSecond line.",data.ListEntries[0].Narrative,"Line breaks as the API keeps them.");
				Assert.AreEqual("Fictional narrative.\r\nSecond line.",data.ListEntries[1].Narrative);
				StringAssert.Contains(Get<Label>(form,"labelNeeds").Text,"Narrative: written");
				Assert.AreEqual("Needed (not saved)",Get<GridOD>(form,"gridProcs").ListGridRows[0].Cells[6].Text);
			});
		}

		[TestMethod]
		public void Separately_SplitsTheRow_AndJoinsItAgain() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				Invoke(form,"SetSeparately",true);
				GridOD gridProcs=Get<GridOD>(form,"gridProcs");
				Assert.AreEqual(2,gridProcs.ListGridRows.Count,"One row for each procedure.");
				Assert.IsTrue(Get<OpenPmsDental.UI.CheckBox>(form,"checkSeparately").Checked);
				Invoke(form,"ShowRow",1);
				CollectionAssert.AreEqual(new long[] { 101,103,106 },GetTicked(form),"Each starts from the shared choice.");
				Assert.AreEqual("Pictures for D2950 (tooth 3): 3 ticked",Get<Label>(form,"labelPictures").Text);
				Untick(form,106);
				CollectionAssert.AreEquivalent(new long[] { 101,103,106 },data.ListEntries[0].ListDocNumsChosen,"Apart, the crown keeps its own.");
				CollectionAssert.AreEquivalent(new long[] { 101,103 },data.ListEntries[1].ListDocNumsChosen);
				Untick(form,106);//ticked again: the same choices
				Invoke(form,"SetSeparately",false);
				Assert.AreEqual(1,gridProcs.ListGridRows.Count,"Joined again.");
				Assert.AreEqual("D2740, D2950",gridProcs.ListGridRows[0].Cells[1].Text);
			});
		}

		[TestMethod]
		public void ADraftThatDiffers_StartsApart() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				GridOD gridProcs=Get<GridOD>(form,"gridProcs");
				Assert.AreEqual(2,gridProcs.ListGridRows.Count);
				Assert.IsTrue(Get<OpenPmsDental.UI.CheckBox>(form,"checkSeparately").Checked,"Apart, in one family: the box can join them.");
				Invoke(form,"ShowRow",1);
				CollectionAssert.AreEqual(new long[] { 103 },GetTicked(form),"The draft's images, not the suggestions.");
				StringAssert.Contains(Get<Label>(form,"labelNeeds").Text,"Still missing: a narrative","Saved and unchanged: the API's check.");
			},() => {
				ProcedureAttachmentsWindowData data=ProcedureAttachmentsGallery.MakeData();
				ProcedureAttachmentsEntry entryBuildUp=data.ListEntries[1];
				entryBuildUp.Attachments!.State=ProcedureAttachmentsClient.StateDraft;
				entryBuildUp.Attachments.DocNums=new List<long> { 103 };
				entryBuildUp.Attachments.Missing=new List<string> { "03" };
				data.SetInitialChoices();
				return data;
			});
		}

		[TestMethod]
		public void NoXrayToSuggest_SaysToTakeOneAndRefresh() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				Assert.AreEqual("Pictures for D2740 (tooth 19): none ticked\r\nNo X-ray of tooth 19 from the last 12 months. Take one in Imaging, then click "
					+"Refresh.",Get<Label>(form,"labelPictures").Text);
				Assert.AreEqual("1 procedure on tooth 19 needs pictures or a narrative for the claim",Get<GridOD>(form,"gridProcs").Title);
				StringAssert.Contains(Get<Label>(form,"labelNeeds").Text,"Radiographs: no picture ticked yet");
				Assert.IsFalse(Get<OpenPmsDental.UI.CheckBox>(form,"checkSeparately").Enabled,"One procedure: nothing to separate.");
			},ProcedureAttachmentsGallery.MakeDataNoXray);
		}

		[TestMethod]
		public void Narrative_IsTheProgramsTextBox_WithTheClaimPhrases() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				ODtextBox textNarrative=Get<ODtextBox>(form,"textNarrative");
				Assert.AreEqual(EnumQuickPasteType.Claim,textNarrative.QuickPasteType,"Edit Claim's note's phrases.");
				Assert.IsTrue(textNarrative.SpellCheckIsEnabled);
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(form,"butQuickPaste").Enabled);
				Assert.IsNotNull(textNarrative.ContextMenuStrip,"The box's own right-click menu (Insert Quick Paste Note).");
			});
		}
	}
}
