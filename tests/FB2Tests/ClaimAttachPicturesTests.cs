// FB-4c (docs/specs/fb4-revisions.md, section 4): what Attach Images shows and how it is chosen, without a window or a database: the pictures
// each on its own (also one in a mount) under their folders in the folders' order, newest first, dated, with their tooth numbers (the mount
// position's when the picture has none, the description when neither has); only the folders chosen for claims (none chosen: all) and only
// files the window may attach. Then the setting's value, and the thumbnail picker's layout and its click, Ctrl and Shift selection.
// Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ClaimAttachPicturesTests {
		private const long DEF_XRAYS=11;
		private const long DEF_PHOTOS=12;
		private const long DEF_CLAIMS=13;
		private static readonly List<Def> _listDefs=new List<Def> {
			new Def { DefNum=DEF_XRAYS,ItemName="X-rays" },
			new Def { DefNum=DEF_PHOTOS,ItemName="Photos" },
			new Def { DefNum=DEF_CLAIMS,ItemName="Claim attachments" },
		};

		private static Document Doc(long docNum,long defNum,string fileName,string date,string teeth="",string description="",long mountItemNum=0) {
			return new Document { DocNum=docNum,DocCategory=defNum,FileName=fileName,DateCreated=DateTime.Parse(date,CultureInfo.InvariantCulture),
				ToothNumbers=teeth,Description=description,MountItemNum=mountItemNum };
		}

		private static List<ClaimAttachPictureGroup> Build(List<Document> listDocuments,List<long> listChosen,Dictionary<long,MountItem>? dictMountItems=null) {
			return ClaimAttachPictures.Build(listDocuments,_listDefs,listChosen,dictMountItems??new Dictionary<long,MountItem>(),
				x => x.EndsWith(".jpg",StringComparison.OrdinalIgnoreCase) || x.EndsWith(".dcm",StringComparison.OrdinalIgnoreCase),
				x => x.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),x => "#"+x,"Other");
		}

		[TestMethod]
		public void Pictures_UnderTheirFolders_InTheFoldersOrder_NewestFirst() {
			List<Document> listDocuments=new List<Document> {
				Doc(1,DEF_PHOTOS,"a.jpg","2026-01-05"),
				Doc(2,DEF_XRAYS,"b.jpg","2025-06-10","3"),
				Doc(3,DEF_XRAYS,"c.dcm","2026-03-01","14,15"),
				Doc(4,DEF_XRAYS,"d.jpg","2026-03-01","30"),
				Doc(5,99,"e.jpg","2024-01-01"),
			};
			List<ClaimAttachPictureGroup> listGroups=Build(listDocuments,new List<long>());
			CollectionAssert.AreEqual(new[] { "X-rays","Photos","Other" },listGroups.Select(x => x.FolderName).ToArray(),
				"the folders' order, an empty folder left out, an unknown folder last");
			CollectionAssert.AreEqual(new long[] { 4,3,2 },listGroups[0].ListPictures.Select(x => x.Document.DocNum).ToArray(),
				"newest first; the same day: the newer row first");
			Assert.AreEqual("2026-03-01\r\n#14,15",listGroups[0].ListPictures[1].Caption);
		}

		[TestMethod]
		public void APictureInAMount_IsShownOnItsOwn_WithItsPositionsTeeth() {
			List<Document> listDocuments=new List<Document> {
				Doc(1,DEF_XRAYS,"bw1.jpg","2026-02-02",mountItemNum:501),
				Doc(2,DEF_XRAYS,"bw2.jpg","2026-02-02",teeth:"2,3",mountItemNum:502),
				Doc(3,DEF_XRAYS,"pa.jpg","2026-02-01",description:"Periapical"),
				Doc(4,DEF_XRAYS,"none.jpg","2026-02-01"),
			};
			Dictionary<long,MountItem> dictMountItems=new Dictionary<long,MountItem> {
				[501]=new MountItem { MountItemNum=501,ToothNumbers="18,19" },
				[502]=new MountItem { MountItemNum=502,ToothNumbers="30,31" },
			};
			List<ClaimAttachPicture> listPictures=Build(listDocuments,new List<long>(),dictMountItems)[0].ListPictures;
			Assert.AreEqual(4,listPictures.Count,"each picture of the mount on its own; the mount is never one tile");
			Dictionary<long,ClaimAttachPicture> dict=listPictures.ToDictionary(x => x.Document.DocNum);
			Assert.AreEqual("#18,19",dict[1].TeethText,"the mount position's teeth when the picture has none");
			Assert.IsTrue(dict[1].HasTeeth);
			Assert.AreEqual("#2,3",dict[2].TeethText,"the picture's own teeth first");
			Assert.AreEqual("Periapical",dict[3].TeethText,"the description when there are no teeth");
			Assert.IsFalse(dict[3].HasTeeth);
			Assert.AreEqual("2026-02-01",dict[4].Caption,"the date alone when neither");
		}

		[TestMethod]
		public void OnlyTheChosenFolders_AndOnlyFilesItMayAttach() {
			List<Document> listDocuments=new List<Document> {
				Doc(1,DEF_PHOTOS,"a.jpg","2026-01-05"),
				Doc(2,DEF_XRAYS,"b.jpg","2026-01-05"),
				Doc(3,DEF_XRAYS,"letter.pdf","2026-01-06"),
				Doc(4,DEF_XRAYS,"","2026-01-07"),
			};
			List<ClaimAttachPictureGroup> listGroups=Build(listDocuments,new List<long> { DEF_XRAYS });
			Assert.AreEqual(1,listGroups.Count);
			CollectionAssert.AreEqual(new long[] { 2 },listGroups[0].ListPictures.Select(x => x.Document.DocNum).ToArray(),
				"the chosen folder only; a file it may not attach and a row with no file left out");
		}

		[TestMethod]
		public void TheSetting_ParsedSafely_FormattedInOrder_NoneMeansAll() {
			CollectionAssert.AreEqual(new long[] { 12,5 },ClaimAttachImageCats.Parse(" 12,x,5,,12,-3,0").ToArray());
			Assert.AreEqual(0,ClaimAttachImageCats.Parse(null).Count);
			Assert.AreEqual("5,12",ClaimAttachImageCats.Format(new long[] { 12,5,12,0 }));
			Assert.AreEqual("",ClaimAttachImageCats.Format(new long[0]));
			Assert.IsTrue(ClaimAttachImageCats.IsShown(7,new List<long>()),"none chosen: every folder");
			Assert.IsFalse(ClaimAttachImageCats.IsShown(7,new List<long> { 5 }));
			CollectionAssert.AreEqual(new long[] { 5,7 },ClaimAttachImageCats.WithShown(new List<long> { 5 },7,true).ToArray());
			CollectionAssert.AreEqual(new long[0],ClaimAttachImageCats.WithShown(new List<long> { 5 },5,false).ToArray());
		}

		[TestMethod]
		public void Picker_Layout_RowsOfAsManyAsFit_UnderEachHeader() {
			//two folders of 5 and 2 tiles, 132 x 160 tiles, 8 px gaps, 24 px headers, 8 px padding, 600 px wide: (584+8)/140 = 4 columns
			ThumbnailPicker.Layout layout=ThumbnailPicker.GetLayout(new[] { 5,2 },600,132,160,8,24,8);
			Assert.AreEqual(4,layout.Columns);
			Assert.AreEqual(new System.Drawing.Rectangle(8,8,584,24),layout.ListHeaders[0]);
			Assert.AreEqual(new System.Drawing.Rectangle(8,40,132,160),layout.ListTiles[0]);
			Assert.AreEqual(new System.Drawing.Rectangle(8+3*140,40,132,160),layout.ListTiles[3]);
			Assert.AreEqual(new System.Drawing.Rectangle(8,40+168,132,160),layout.ListTiles[4],"the fifth starts the second row");
			int yHeader2=40+2*168;
			Assert.AreEqual(yHeader2,layout.ListHeaders[1].Y);
			Assert.AreEqual(yHeader2+32,layout.ListTiles[5].Y);
			Assert.AreEqual(yHeader2+32+168-8+8,layout.HeightTotal,"the last row, then the padding");
			Assert.AreEqual(1,ThumbnailPicker.GetLayout(new[] { 3 },50,132,160,8,24,8).Columns,"never fewer than one column");
		}

		[TestMethod]
		public void Picker_ClickCtrlShift_SelectAsAList() {
			StaRunner.Run(() => {
				using ThumbnailPicker picker=new ThumbnailPicker();
				List<ThumbnailPicker.Group> listGroups=new List<ThumbnailPicker.Group> {
					new ThumbnailPicker.Group { Title="X-rays",ListTiles=Enumerable.Range(0,4).Select(x => new ThumbnailPicker.Tile { Tag=x }).ToList() },
					new ThumbnailPicker.Group { Title="Photos",ListTiles=Enumerable.Range(4,3).Select(x => new ThumbnailPicker.Tile { Tag=x }).ToList() },
				};
				picker.SetGroups(listGroups);
				IReadOnlyList<ThumbnailPicker.Tile> listTiles=picker.ListTiles;
				int countChanged=0;
				picker.SelectionChanged+=(sender,e) => countChanged++;
				picker.Select(listTiles[1],isControl:false,isShift:false);
				CollectionAssert.AreEqual(new object?[] { 1 },picker.GetSelected().Select(x => x.Tag).ToArray());
				picker.Select(listTiles[5],isControl:false,isShift:true);
				CollectionAssert.AreEqual(new object?[] { 1,2,3,4,5 },picker.GetSelected().Select(x => x.Tag).ToArray(),"Shift: the run, across folders");
				picker.Select(listTiles[3],isControl:true,isShift:false);
				CollectionAssert.AreEqual(new object?[] { 1,2,4,5 },picker.GetSelected().Select(x => x.Tag).ToArray(),"Ctrl: one taken out");
				Assert.AreEqual(1,picker.GetTileCurrent()?.Tag,"the tile last clicked is not selected: the first selected");
				picker.Select(listTiles[6],isControl:true,isShift:false);
				Assert.AreEqual(6,picker.GetTileCurrent()?.Tag,"the tile last clicked");
				picker.Select(listTiles[0],isControl:false,isShift:false);
				CollectionAssert.AreEqual(new object?[] { 0 },picker.GetSelected().Select(x => x.Tag).ToArray(),"a plain click: that one alone");
				Assert.AreEqual(5,countChanged);
			});
		}
	}
}
