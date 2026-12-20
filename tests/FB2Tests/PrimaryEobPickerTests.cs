// PRIMARY-EOB (docs/specs/primary-eob-attach.md, section 1; docs/port-notes/PRIMARY-EOB.md): the thumbnail picker's folder note, on header lines
// of its own that only a folder with a note has, and its tiles that cannot be picked (a click, Shift, Ctrl, Ctrl+A and the arrow keys skip them);
// and Attach Images' EOB folders built from scans without a window or a database: the payment's title, the bulk check's note, a tile for each
// page "Page n of total", one tile that cannot be picked for a scan that cannot be sent, the picked pages grouped by payment. Synthetic values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace FB2Tests {
	[TestClass]
	public class PrimaryEobPickerTests {
		///<summary>The picker with its key handling reachable from the test.</summary>
		private sealed class PickerKeys:ThumbnailPicker {
			public void Press(Keys keys) {
				OnKeyDown(new KeyEventArgs(keys));
			}
		}

		///<summary>Each header its own height: a folder with a note is higher by its lines, the others keep one line.</summary>
		[TestMethod]
		public void Layout_HeaderWithANote_IsHigher_OthersKeepOneLine() {
			ThumbnailPicker.Layout layout=ThumbnailPicker.GetLayout(new[] { 4,2 },new[] { 24+16,24 },600,132,160,8,8);
			Assert.AreEqual(new Rectangle(8,8,584,40),layout.ListHeaders[0]);
			Assert.AreEqual(8+40+8,layout.ListTiles[0].Y,"the tiles under the higher header");
			Assert.AreEqual(24,layout.ListHeaders[1].Height);
			Assert.AreEqual(layout.ListTiles[0].Y+168,layout.ListHeaders[1].Y);
			ThumbnailPicker.Layout layoutOld=ThumbnailPicker.GetLayout(new[] { 4,2 },600,132,160,8,24,8);
			ThumbnailPicker.Layout layoutSame=ThumbnailPicker.GetLayout(new[] { 4,2 },new[] { 24,24 },600,132,160,8,8);
			CollectionAssert.AreEqual(layoutOld.ListHeaders,layoutSame.ListHeaders,"one height for all is the layout of before");
			CollectionAssert.AreEqual(layoutOld.ListTiles,layoutSame.ListTiles);
			Assert.AreEqual(layoutOld.HeightTotal,layoutSame.HeightTotal);
		}

		///<summary>Tiles 1 and 4 cannot be picked: a click on one changes nothing, a Shift run leaves them out, Ctrl+A selects the others, the arrow keys
		///and Home and End move past them.</summary>
		[TestMethod]
		public void TilesThatCannotBePicked_SkippedByClickShiftCtrlAAndArrows() {
			StaRunner.Run(() => {
				using PickerKeys picker=new PickerKeys();
				picker.Size=new Size(1200,600);
				List<ThumbnailPicker.Tile> listTiles=Enumerable.Range(0,6).Select(x => new ThumbnailPicker.Tile { Tag=x,IsPickable=x!=1 && x!=4 }).ToList();
				picker.SetGroups(new List<ThumbnailPicker.Group> {
					new ThumbnailPicker.Group { Title="Primary EOB",ListTiles=listTiles.Take(5).ToList(),ListNoteLines=new List<string> { "(note)" } },
					new ThumbnailPicker.Group { Title="FMXs",ListTiles=listTiles.Skip(5).ToList() },
				});
				picker.Select(listTiles[1],isControl:false,isShift:false);
				Assert.AreEqual(0,picker.GetSelected().Count,"a click on a tile that cannot be picked");
				picker.Select(listTiles[1],isControl:true,isShift:false);
				Assert.AreEqual(0,picker.GetSelected().Count,"Ctrl+click on it");
				picker.Select(listTiles[0],isControl:false,isShift:false);
				picker.Select(listTiles[5],isControl:false,isShift:true);
				CollectionAssert.AreEqual(new object?[] { 0,2,3,5 },picker.GetSelected().Select(x => x.Tag).ToArray(),"Shift: the run without them");
				picker.Select(listTiles[4],isControl:false,isShift:true);
				CollectionAssert.AreEqual(new object?[] { 0,2,3,5 },picker.GetSelected().Select(x => x.Tag).ToArray(),"Shift+click on one changes nothing");
				picker.Press(Keys.Control|Keys.A);
				CollectionAssert.AreEqual(new object?[] { 0,2,3,5 },picker.GetSelected().Select(x => x.Tag).ToArray(),"Ctrl+A: every tile that can be picked");
				picker.SetSelected(listTiles);
				CollectionAssert.AreEqual(new object?[] { 0,2,3,5 },picker.GetSelected().Select(x => x.Tag).ToArray(),"SetSelected leaves them out too");
				picker.Select(listTiles[0],isControl:false,isShift:false);
				picker.Press(Keys.Right);
				Assert.AreEqual(2,picker.GetTileCurrent()?.Tag,"Right past tile 1");
				picker.Press(Keys.Right);
				picker.Press(Keys.Right);
				Assert.AreEqual(5,picker.GetTileCurrent()?.Tag,"Right past tile 4, into the next folder");
				picker.Press(Keys.Left);
				Assert.AreEqual(3,picker.GetTileCurrent()?.Tag,"Left past tile 4");
				picker.Press(Keys.Home);
				Assert.AreEqual(0,picker.GetTileCurrent()?.Tag);
				picker.Press(Keys.End);
				Assert.AreEqual(5,picker.GetTileCurrent()?.Tag);
				picker.Press(Keys.Shift|Keys.Home);
				CollectionAssert.AreEqual(new object?[] { 0,2,3,5 },picker.GetSelected().Select(x => x.Tag).ToArray(),"Shift+Home: the run without them");
			});
		}

		[TestMethod]
		public void OnlyTilesThatCannotBePicked_NothingSelected_KeysDoNothing() {
			StaRunner.Run(() => {
				using PickerKeys picker=new PickerKeys();
				picker.Size=new Size(600,400);
				List<ThumbnailPicker.Tile> listTiles=new List<ThumbnailPicker.Tile> { new ThumbnailPicker.Tile { Tag=0,IsPickable=false } };
				picker.SetGroups(new List<ThumbnailPicker.Group> { new ThumbnailPicker.Group { Title="Primary EOB",ListTiles=listTiles } });
				picker.Press(Keys.Right);
				picker.Press(Keys.Control|Keys.A);
				picker.Press(Keys.Space);
				Assert.AreEqual(0,picker.GetSelected().Count);
				Assert.IsNull(picker.GetTileCurrent());
			});
		}

		private static PrimaryEobScan Scan(long eobAttachNum,string fileName,int countPages,string textNoPicture="") {
			PrimaryEobScan scan=new PrimaryEobScan { EobAttach=new EobAttach { EobAttachNum=eobAttachNum,FileName=fileName },
				Kind=PrimaryEobs.GetScanKind(fileName),TextNoPicture=textNoPicture };
			if(textNoPicture=="") {
				scan.FileBytes=new byte[] { 1 };
				for(int i=0;i<countPages;i++) {
					scan.ListThumbnails.Add(new Bitmap(4,4));
				}
			}
			return scan;
		}

		///<summary>A bulk check's folder of a three-page PDF and a TIFF, and a single-patient payment's picture: titles, note, page lines, the TIFF's
		///tile that cannot be picked and has no line, the thumbnails handed to the tiles; the picked pages grouped by payment in the order shown.</summary>
		[TestMethod]
		public void BuildGroups_PagesNumbered_TiffNotPickable_GroupByPayment() {
			CultureInfo cultureInfoBefore=Thread.CurrentThread.CurrentCulture;
			try {
				CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
				cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
				Thread.CurrentThread.CurrentCulture=cultureInfo;
				PrimaryEobPayment paymentBulk=new PrimaryEobPayment { CountOtherPatients=3,ClaimPayment=new ClaimPayment { ClaimPaymentNum=500,
					CarrierName="Example Dental Plan",CheckNum="4417",CheckDate=new DateTime(2026,12,10),CheckAmt=1284 } };
				PrimaryEobPayment paymentOne=new PrimaryEobPayment { ClaimPayment=new ClaimPayment { ClaimPaymentNum=501,
					CarrierName="Example Dental Plan",CheckNum="77",CheckDate=new DateTime(2026,12,2),CheckAmt=96 } };
				PrimaryEobScan scanPdf=Scan(1,"eob.pdf",3);
				PrimaryEobScan scanTiff=Scan(2,"eob.tif",0,PrimaryEobs.GetUnsendableText("eob.tif"));
				PrimaryEobScan scanPicture=Scan(3,"eob.jpg",1);
				Bitmap? bitmapFirst=scanPdf.ListThumbnails[0];
				List<ThumbnailPicker.Group> listGroups=PrimaryEobTiles.BuildGroups(new List<(PrimaryEobPayment payment,List<PrimaryEobScan> listScans)> {
					(paymentBulk,new List<PrimaryEobScan> { scanPdf,scanTiff }),(paymentOne,new List<PrimaryEobScan> { scanPicture }) },hasEobAttached:false);
				try {
					Assert.AreEqual(2,listGroups.Count);
					Assert.AreEqual("Primary EOB: Example Dental Plan, check 4417, 12/10/2026, $1,284.00",listGroups[0].Title);
					CollectionAssert.AreEqual(new[] { "(also pays 3 other patients: pick this patient's pages)" },listGroups[0].ListNoteLines);
					Assert.AreEqual(0,listGroups[1].ListNoteLines.Count);
					CollectionAssert.AreEqual(new[] { "Page 1 of 3","Page 2 of 3","Page 3 of 3","" },listGroups[0].ListTiles.Select(x => x.Line1).ToArray());
					ThumbnailPicker.Tile tileTiff=listGroups[0].ListTiles[3];
					Assert.IsFalse(tileTiff.IsPickable);
					Assert.AreEqual("This file cannot be sent as the EOB (.tif)",tileTiff.TextNoPicture);
					Assert.IsNull(tileTiff.Tag);
					Assert.AreSame(bitmapFirst,listGroups[0].ListTiles[0].Bitmap,"the thumbnail handed to its tile");
					Assert.IsTrue(scanPdf.ListThumbnails.All(x => x==null),"the scan no longer owns it");
					Assert.AreEqual("Page 1 of 1",listGroups[1].ListTiles[0].Line1);
					PrimaryEobTag tag=(PrimaryEobTag)listGroups[0].ListTiles[1].Tag!;
					Assert.AreEqual(1,tag.Page.IdxPdfPage);
					Assert.AreEqual(1L,tag.Page.EobAttachNum);
					Assert.AreSame(paymentBulk,tag.Payment);
					List<PrimaryEobTag> listPicked=new List<PrimaryEobTag> { (PrimaryEobTag)listGroups[0].ListTiles[2].Tag!,
						(PrimaryEobTag)listGroups[1].ListTiles[0].Tag!,(PrimaryEobTag)listGroups[0].ListTiles[0].Tag! };
					List<(PrimaryEobPayment payment,List<PrimaryEobTag> listTags)> listByPayment=PrimaryEobTiles.GroupByPayment(listPicked);
					Assert.AreEqual(2,listByPayment.Count,"two payments, two attachments");
					Assert.AreSame(paymentBulk,listByPayment[0].payment);
					CollectionAssert.AreEqual(new[] { 2,0 },listByPayment[0].listTags.Select(x => x.Page.IdxPdfPage).ToArray(),"in the order given");
					List<ThumbnailPicker.Group> listGroupsAttached=PrimaryEobTiles.BuildGroups(new List<(PrimaryEobPayment payment,List<PrimaryEobScan> listScans)> {
						(paymentOne,new List<PrimaryEobScan> { Scan(4,"eob.png",1) }) },hasEobAttached:true);
					CollectionAssert.AreEqual(new[] { "(the claim already has a primary EOB attached)" },listGroupsAttached[0].ListNoteLines);
					listGroupsAttached[0].ListTiles[0].Bitmap?.Dispose();
				}
				finally {
					foreach(ThumbnailPicker.Tile tile in listGroups.SelectMany(x => x.ListTiles)) {
						tile.Bitmap?.Dispose();
					}
				}
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfoBefore;
			}
		}

		///<summary>A scan that cannot be sent is never read; one that cannot be read is one tile saying so, the reason in the log.</summary>
		[TestMethod]
		public void LoadScan_TiffNotRead_UnreadableIsATile() {
			int countReads=0;
			PrimaryEobScan scanTiff=PrimaryEobTiles.LoadScan(new EobAttach { EobAttachNum=1,FileName="eob.tiff" },x => { countReads++; return (new byte[] { 1 },""); },
				120,Color.White);
			Assert.AreEqual(0,countReads);
			Assert.IsFalse(scanTiff.IsPickable);
			Assert.AreEqual("This file cannot be sent as the EOB (.tiff)",scanTiff.TextNoPicture);
			PrimaryEobScan scanMissing=PrimaryEobTiles.LoadScan(new EobAttach { EobAttachNum=2,FileName="eob.jpg" },x => (null,"the file is empty or missing"),
				120,Color.White);
			Assert.IsFalse(scanMissing.IsPickable);
			Assert.AreEqual("This scan cannot be read",scanMissing.TextNoPicture);
			PrimaryEobScan scanThrows=PrimaryEobTiles.LoadScan(new EobAttach { EobAttachNum=3,FileName="eob.jpg" },
				x => throw new System.IO.IOException("synthetic"),120,Color.White);
			Assert.AreEqual("This scan cannot be read",scanThrows.TextNoPicture);
			PrimaryEobScan scanBroken=PrimaryEobTiles.LoadScan(new EobAttach { EobAttachNum=4,FileName="eob.png" },x => (new byte[] { 1,2,3 },""),120,Color.White);
			Assert.AreEqual("This picture cannot be read",scanBroken.TextNoPicture);
			using Bitmap bitmap=new Bitmap(50,80);
			using System.IO.MemoryStream memoryStream=new System.IO.MemoryStream();
			bitmap.Save(memoryStream,System.Drawing.Imaging.ImageFormat.Png);
			using PrimaryEobScan scanPicture=PrimaryEobTiles.LoadScan(new EobAttach { EobAttachNum=5,FileName="eob.png" },x => (memoryStream.ToArray(),""),120,
				Color.White);
			Assert.IsTrue(scanPicture.IsPickable);
			Assert.AreEqual(1,scanPicture.ListThumbnails.Count);
			Assert.AreEqual(new Size(120,120),scanPicture.ListThumbnails[0]!.Size,"fitted into the picker's square");
		}
	}
}
