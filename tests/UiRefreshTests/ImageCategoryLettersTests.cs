// The window of an image category writes back the letters that it has no box for: L, "Show in Patient Portal", which nothing reads any more (docs/specs/share-images.md, section 8).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ImageCategoryLettersTests {
		[TestMethod]
		public void AStoredLetterWithoutABox_StaysInItsPlace() {
			Assert.AreEqual("XFLS",ImageCategoryLetters.GetToSave("XFS","XFLS"),"opened and saved: as it was");
			Assert.AreEqual("ML",ImageCategoryLetters.GetToSave("M","XL"),"X was unticked, M ticked");
			Assert.AreEqual("",ImageCategoryLetters.GetToSave("","XM"),"every box unticked");
			Assert.AreEqual("X",ImageCategoryLetters.GetToSave("X",""),"never given to a category that hadn't it");
			Assert.AreEqual("XLQ",ImageCategoryLetters.GetToSave("X","LQ"),"a letter that the program doesn't know");
			Assert.AreEqual("",ImageCategoryLetters.GetToSave("",null),"a new category");
		}

		[TestMethod]
		public void TheWindow_HasABoxForEachOfItsLetters_AndNoneForThePortal() {
			string designer=File.ReadAllText(Path.Combine(RepoPaths.Root(),"OpenPmsDental","Forms","FormDefEditImages.designer.cs"));
			string code=File.ReadAllText(Path.Combine(RepoPaths.Root(),"OpenPmsDental","Forms","FormDefEditImages.cs"));
			foreach(char letter in ImageCategoryLetters.WithBox) {
				StringAssert.Contains(designer,".Text = \"("+letter+") ");
				StringAssert.Contains(code,"itemVal+=\""+letter+"\"");
			}
			Assert.IsFalse(designer.Contains("(L)"),"Nothing may say that patients see a whole category.");
			StringAssert.Contains(code,"ImageCategoryLetters.GetToSave(itemVal,_def.ItemValue)");
		}
	}
}
