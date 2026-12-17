// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): Attachments for the Claim, built and filled with the gallery's fictional
// data, never shown; no database, no API. The provider sees the API's suggestions ticked and Complete offered; anyone else sees Complete not
// offered and who completes; ticking a picture marks the procedure changed and keeps a chosen picture the picker does not show.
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
using OpenPmsDentalBusiness.Eclaims;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ProcedureAttachmentsWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static T Get<T>(Form form,string name) {
			return (T)(form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name));
		}

		private static void Check(long userProvNum,Action<FormProcedureAttachments,ProcedureAttachmentsWindowData> actionCheck) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using FormProcedureAttachments form=new FormProcedureAttachments();
				ProcedureAttachmentsWindowData data=ProcedureAttachmentsGallery.MakeData();
				ProcedureAttachmentsGallery.Fill(form,data,userProvNum);
				actionCheck(form,data);
			});
		}

		private static List<long> GetTicked(Form form) {
			return Get<ThumbnailPicker>(form,"thumbnailPicker").GetSelected().Select(x => ((Document)x.Tag!).DocNum).OrderBy(x => x).ToList();
		}

		[TestMethod]
		public void Provider_SeesTheSuggestionsTicked_AndComplete() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				CollectionAssert.AreEqual(new long[] { 101,103,106 },GetTicked(form),"The API's suggestions for the crown.");
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(form,"butComplete").Enabled);
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(form,"butSaveDraft").Enabled,"The suggestions are not saved yet.");
				StringAssert.Contains(Get<Label>(form,"labelNeeds").Text,"Primary payer: radiographs, a narrative");
				StringAssert.Contains(Get<Label>(form,"labelNeeds").Text,"Secondary payer: radiographs (recommended: photographs)");
				StringAssert.StartsWith(Get<Label>(form,"labelHint").Text,"Click a picture to tick it");
				Assert.AreEqual(3,Get<GridOD>(form,"gridProcs").ListGridRows.Count);
				Assert.AreEqual("",Get<TextBox>(form,"textNarrative").Text,"The narrative starts empty: nothing is written for the provider.");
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
		public void ADraft_ShowsItsOwnChoice_AndANotNeededProcedureOffersNothing() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				form.GetType().GetMethod("ShowEntry",FLAGS)!.Invoke(form,new object[] { 1 });
				CollectionAssert.AreEqual(new long[] { 103 },GetTicked(form),"The draft's images, not the suggestions.");
				StringAssert.Contains(Get<Label>(form,"labelNeeds").Text,"Still missing: a narrative");
				form.GetType().GetMethod("ShowEntry",FLAGS)!.Invoke(form,new object[] { 2 });
				Assert.IsFalse(Get<OpenPmsDental.UI.Button>(form,"butComplete").Enabled,"The prophylaxis needs nothing.");
			});
		}

		[TestMethod]
		public void TickingAPicture_ChangesTheChoice() {
			Check(ProcedureAttachmentsGallery.PROV_NUM,(form,data) => {
				form.GetType().GetMethod("ShowEntry",FLAGS)!.Invoke(form,new object[] { 1 });
				ProcedureAttachmentsEntry entry=data.ListEntries[1];
				entry.ListDocNumsChosen.Add(999);//chosen elsewhere, not a picture the window shows
				entry.ListDocNumsStart.Add(999);
				ThumbnailPicker thumbnailPicker=Get<ThumbnailPicker>(form,"thumbnailPicker");
				ThumbnailPicker.Tile tile=thumbnailPicker.ListTiles.First(x => ((Document)x.Tag!).DocNum==104);
				thumbnailPicker.Select(tile,isControl:true,isShift:false);
				CollectionAssert.AreEquivalent(new long[] { 999,103,104 },entry.ListDocNumsChosen);
				Assert.IsTrue(entry.IsChanged);
				Assert.IsTrue(entry.IsEdited);
				Assert.AreEqual("Draft (not saved)",Get<GridOD>(form,"gridProcs").ListGridRows[1].Cells[6].Text);
				Get<TextBox>(form,"textNarrative").Text="Fictional narrative.";
				Assert.AreEqual("Fictional narrative.",entry.Narrative);
			});
		}
	}
}
