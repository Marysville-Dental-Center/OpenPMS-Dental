// READS-FORMS (docs/port-notes/READS-FORMS.md, section 10): the images of a patient that are on a sheet, on paper and in the window that fills it, through the OpenPMS API and from the scratch database with
// its images folder: the same pictures, asked for as the sheet's. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Document=OpenPmsDentalBusiness.Document;
using Sheet=OpenPmsDentalBusiness.Sheet;
using SheetField=OpenPmsDentalBusiness.SheetField;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SheetPictureReadTests {
		private const int WIDTH=300;
		private const int HEIGHT=200;
		private static string _dbName="";
		private string _folderTemp="";
		private ImagesDb _imagesDb=null!;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			if(ScratchDb.GetSkipReason()!=null) {
				return;
			}
			ClearPrefs();
			_dbName=ScratchDb.NewName();
			ScratchDb.Create(_dbName);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_dbName!="") {
				ScratchDb.Drop(_dbName);
			}
		}

		private static void ClearPrefs() {
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();
			}
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_dbName=="") {
				Assert.Inconclusive(ScratchDb.GetSkipReason()??"No database.");
			}
			ClearPrefs();
			_folderTemp=Directory.CreateTempSubdirectory("OpmsSheetPictures").FullName;
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_imagesDb=new ImagesDb(Path.Combine(_folderTemp,"Images"));
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_folderTemp!="") {
				Directory.Delete(_folderTemp,recursive:true);
			}
			ClearPrefs();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		///<summary>Runs with the images read through the API. Returns what it asked for.</summary>
		private List<string> RunByApi(Action action) {
			using PatientsKit patientsKit=new PatientsKit();
			_=new ImagesPractice(patientsKit.Server,_imagesDb.Read);
			try {
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images;
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
				patientsKit.TakeRequests();
				action();
				return patientsKit.TakeRequests().ConvertAll(Uri.UnescapeDataString);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		private Sheet MakeSheet(string fieldValue) {
			return new Sheet { PatNum=_imagesDb.Anna.PatNum,SheetNum=77,Width=WIDTH,Height=HEIGHT,SheetFields=new List<SheetField> {
				new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue=fieldValue,Width=WIDTH,Height=HEIGHT } } };
		}

		///<summary>The field as it is printed; what is left blank stays red.</summary>
		private static Bitmap Draw(Sheet sheet) {
			Bitmap bitmap=new Bitmap(WIDTH,HEIGHT);
			using Graphics g=Graphics.FromImage(bitmap);
			g.Clear(Color.Red);
			using IDisposable? patImages=SheetPictures.UsePatImages(sheet);
			//By its name: the method also takes a page of a PDF, whose library this project does not have.
			typeof(SheetDrawingJob).GetMethod(nameof(SheetDrawingJob.DrawFieldImage))!.Invoke(new SheetDrawingJob(),new object?[] { sheet.SheetFields[0],g,null,null });
			return bitmap;
		}

		private static bool IsBlank(Bitmap bitmap) {
			return Enumerable.Range(0,WIDTH).All(x => Enumerable.Range(0,HEIGHT).All(y => bitmap.GetPixel(x,y).ToArgb()==Color.Red.ToArgb()));
		}

		private static void AssertSame(Bitmap bitmapDb,Bitmap bitmapApi,string name) {
			Assert.AreEqual(bitmapDb.Size,bitmapApi.Size,name);
			for(int x=0;x<bitmapDb.Width;x++) {
				for(int y=0;y<bitmapDb.Height;y++) {
					Assert.AreEqual(bitmapDb.GetPixel(x,y),bitmapApi.GetPixel(x,y),name+" at "+x+", "+y);
				}
			}
		}

		///<summary>Cropped, turned, with its filters; a plain one; a mount; and what leaves the field blank: a file that is gone, one that is no picture, an image and a mount that are gone.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void OnPaper_ThePicturesAreTheSame() {
			(string name,string fieldValue,bool isBlank)[] arrayFields=new[] { ("photo",_imagesDb.Photo.DocNum.ToString(),false),("form",_imagesDb.Signed.DocNum.ToString(),false),
				("mount","MountNum:"+_imagesDb.Mount.MountNum,false),("without its file",_imagesDb.Missing.DocNum.ToString(),true),("text",_imagesDb.Text.DocNum.ToString(),true),
				("image gone","999999",true),("mount gone","MountNum:999999",true) };
			List<Bitmap> listBitmapsDb=arrayFields.Select(x => Draw(MakeSheet(x.fieldValue))).ToList();
			List<string> listAsked=RunByApi(() => {
				for(int i=0;i<arrayFields.Length;i++) {
					using Bitmap bitmap=Draw(MakeSheet(arrayFields[i].fieldValue));
					Assert.AreEqual(arrayFields[i].isBlank,IsBlank(bitmap),arrayFields[i].name);
					AssertSame(listBitmapsDb[i],bitmap,arrayFields[i].name);
				}
			});
			listBitmapsDb.ForEach(x => x.Dispose());
			//Somebody who may see the sheet need not have the Images module: each image is asked for as the sheet's.
			string access="For=Sheet&PatNum="+_imagesDb.Anna.PatNum+"&SheetNum=77";
			Assert.AreEqual("",string.Join("\n",listAsked.Where(x => (x.Contains("/documents/",StringComparison.Ordinal) || x.Contains("/mounts/",StringComparison.Ordinal)) && !x.Contains(access,StringComparison.Ordinal))));
			Assert.IsTrue(listAsked.Contains("GET /documents/"+_imagesDb.Photo.DocNum+"/View?"+access),string.Join("\n",listAsked));
		}

		///<summary>The window that fills the sheet shows the drawings, too.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void InTheWindow_ThePicturesAreTheSame() {
			using Bitmap bitmapPhotoDb=ImageHelper.GetBitmapOfDocumentFromDb(_imagesDb.Photo.DocNum);
			using Bitmap bitmapMountDb=MountHelper.GetBitmapOfMountFromDb(_imagesDb.Mount.MountNum);
			RunByApi(() => {
				using IDisposable? patImages=SheetPictures.UsePatImages(MakeSheet(""));
				using Bitmap bitmapPhoto=ImageHelper.GetBitmapOfDocumentFromDb(_imagesDb.Photo.DocNum);
				AssertSame(bitmapPhotoDb,bitmapPhoto,"photo");
				using Bitmap bitmapMount=MountHelper.GetBitmapOfMountFromDb(_imagesDb.Mount.MountNum);
				AssertSame(bitmapMountDb,bitmapMount,"mount");
				Assert.IsNull(ImageHelper.GetBitmapOfDocumentFromDb(999999));
				Assert.IsNull(MountHelper.GetBitmapOfMountFromDb(999999));
				Assert.IsNull(ImageHelper.GetBitmapOfDocumentFromDb(0));
			});
		}

		///<summary>The heights before printing are worked out without the images, and a picture that is gone keeps its place.</summary>
		[TestMethod]
		public void Heights_AskForNoImage() {
			Sheet sheet=MakeSheet(_imagesDb.Missing.DocNum.ToString());
			List<string> listAsked=RunByApi(() => SheetUtil.CalculateHeights(sheet));
			Assert.AreEqual(HEIGHT,sheet.SheetFields[0].Height);
			Assert.AreEqual("",string.Join("\n",listAsked));
		}
	}
}
