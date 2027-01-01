// READS-FILES (docs/specs/api-practice-files.md): the practice's own files through the OpenPMS API, against a stand-in: each is asked for once, a changed one shows, one that isn't there is treated as in
// the program's own folder, and while the server doesn't serve them the program opens that folder. This suite has no such folder: whatever opened it would fail. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PracticeFilesTests {
		private sealed class Clock:TimeProvider {
			public DateTimeOffset Now=new DateTimeOffset(2026,3,4,8,0,0,TimeSpan.Zero);

			public override DateTimeOffset GetUtcNow() {
				return Now;
			}
		}

		private AreaKit _kit=null!;
		private FakePracticeFiles _files=null!;
		private Clock _clock=null!;
		private int _countWaits;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Images);
			_files=new FakePracticeFiles();
			_kit.Server.FuncRaw=_files.Answer;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			Clinics.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ClinicCrud.ListToTable(new List<Clinic>()));//a practice without clinics
			PracticeFiles.TimeProviderCur=_clock=new Clock();
			_countWaits=0;
			PracticeFiles.ActionWait=action => {
				_countWaits++;
				action();
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			PracticeFiles.TimeProviderCur=TimeProvider.System;
			PracticeFiles.ActionWait=null;
			_kit.Dispose();
		}

		private void AssertCalls(string message,params string[] arrayCalls) {
			CollectionAssert.AreEqual(arrayCalls,_files.ListCalls,message+": "+string.Join(", ",_files.ListCalls));
			_files.ListCalls.Clear();
		}

		#region Files
		[TestMethod]
		public void File_IsAskedForOnceAMinute_AndAChangedOneShows() {
			byte[] arrayRed=FakePracticeFiles.MakePicture(Color.Red);
			_files.Files["SheetImages/logo.png"]=arrayRed;
			CollectionAssert.AreEqual(arrayRed,PracticeFiles.Get(PracticeFolder.SheetImages,"logo.png")!.Bytes);
			AssertCalls("the first use","get SheetImages/logo.png");
			CollectionAssert.AreEqual(arrayRed,PracticeFiles.Get(PracticeFolder.SheetImages,"logo.png")!.Bytes);
			AssertCalls("again at once");
			Assert.AreEqual(1,_countWaits,"what is in memory shows no waiting");
			_clock.Now=_clock.Now.AddSeconds(61);
			CollectionAssert.AreEqual(arrayRed,PracticeFiles.Get(PracticeFolder.SheetImages,"logo.png")!.Bytes);
			AssertCalls("a minute later","get SheetImages/logo.png unchanged");
			byte[] arrayBlue=FakePracticeFiles.MakePicture(Color.Blue);
			_files.Files["SheetImages/logo.png"]=arrayBlue;
			CollectionAssert.AreEqual(arrayRed,PracticeFiles.Find(PracticeFolder.SheetImages,"logo.png")!.Bytes,"drawing takes what was loaded");
			_clock.Now=_clock.Now.AddSeconds(61);
			CollectionAssert.AreEqual(arrayRed,PracticeFiles.Find(PracticeFolder.SheetImages,"logo.png")!.Bytes,"however long the print takes");
			AssertCalls("nothing is asked while it draws");
			CollectionAssert.AreEqual(arrayBlue,PracticeFiles.Get(PracticeFolder.SheetImages,"logo.png")!.Bytes);
			AssertCalls("the next use","get SheetImages/logo.png");
		}

		[TestMethod]
		public void File_ThatIsntThere_IsKnownAsMissing() {
			Assert.IsNull(PracticeFiles.Get(PracticeFolder.Wiki,"gone.png")!.Bytes);
			Assert.IsNull(PracticeFiles.Get(PracticeFolder.Wiki,"gone.png")!.OpenBitmap());
			AssertCalls("asked once","get Wiki/gone.png missing");
			Assert.IsNull(PracticeFiles.Get(PracticeFolder.Wiki,"")!.Bytes);
			AssertCalls("no name, no question");
			_files.Files["Wiki/text.png"]=new byte[] { 1,2,3 };
			Assert.IsNull(PracticeFiles.Get(PracticeFolder.Wiki,"text.png")!.OpenBitmap(),"no picture");
			_files.Files["Wiki/plans/a.png"]=FakePracticeFiles.MakePicture(Color.Red);
			using Bitmap bitmap=PracticeFiles.Get(PracticeFolder.Wiki,"plans\\a.png")!.OpenBitmap()!;
			Assert.AreEqual(40,bitmap.Width);
		}

		[TestMethod]
		public void NotServed_TheProgramOpensItsOwnFolder_AndAsksAgainLater() {
			foreach(string code in new[] { "files_not_accepted","store_not_folder" }) {
				_files.Refused=("",code);
				Assert.IsTrue(PracticeFiles.IsServed(PracticeFolder.EmailImages),"not known yet");
				Assert.IsNull(PracticeFiles.Get(PracticeFolder.EmailImages,"a.png"),code);
				Assert.IsNull(PracticeFiles.Find(PracticeFolder.EmailImages,"b.png"),code);
				Assert.IsNull(PracticeFiles.GetNames(PracticeFolder.EmailImages),code);
				Assert.IsFalse(PracticeFiles.IsServed(PracticeFolder.EmailImages));
				AssertCalls("asked once a minute","refused EmailImages");
				_clock.Now=_clock.Now.AddSeconds(61);
			}
			_files.Refused=("LetterTemplates","folder_not_served");
			Assert.IsNull(PracticeFiles.GetNames(PracticeFolder.LetterTemplates));
			Assert.AreEqual(0,PracticeFiles.GetNames(PracticeFolder.EmailImages)!.Count,"only the folder of the letters is elsewhere");
		}

		[TestMethod]
		public void Off_NothingIsAsked() {
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsNull(PracticeFiles.Get(PracticeFolder.Wiki,"a.png"));
			Assert.IsNull(PracticeFiles.Find(PracticeFolder.Wiki,"a.png"));
			Assert.IsNull(PracticeFiles.GetNames(PracticeFolder.Wiki));
			Assert.IsFalse(PracticeFiles.Load(PracticeFolder.Wiki,new[] { "a.png" }));
			Assert.IsFalse(PracticeFiles.IsServed(PracticeFolder.Wiki));
			Assert.AreEqual(0,_kit.Server.GetRequests().Count);
		}

		///<summary>Without an answer nothing is said to be missing. A picture read before is used on.</summary>
		[TestMethod]
		public void NoAnswer_IsAnError_ButForWhatWasReadBefore() {
			_files.Files["ClaimForms/form.png"]=FakePracticeFiles.MakePicture(Color.Red);
			PracticeFiles.Get(PracticeFolder.ClaimForms,"form.png");
			_files.Broken=(503,"store_unavailable");
			Assert.AreEqual("store_unavailable",Assert.Throws<ApiException>(() => PracticeFiles.Get(PracticeFolder.ClaimForms,"other.png")).Code);
			_clock.Now=_clock.Now.AddSeconds(61);
			_kit.Server.Dispose();
			Assert.IsNotNull(PracticeFiles.Get(PracticeFolder.ClaimForms,"form.png")!.Bytes);
			Assert.Throws<ApiException>(() => PracticeFiles.Get(PracticeFolder.ClaimForms,"third.png"));
		}
		#endregion Files

		#region New files
		[TestMethod]
		public void Names_AreThoseOfTheFolderItself() {
			foreach(string key in new[] { "Wiki/b.png","Wiki/A.png","Wiki/sub/c.png","EmailImages/d.png" }) {
				_files.Files[key]=FakePracticeFiles.MakePicture(Color.Red);
			}
			CollectionAssert.AreEqual(new[] { "A.png","b.png" },PracticeFiles.GetNames(PracticeFolder.Wiki));
		}

		[TestMethod]
		public void Upload_StoresOnce_AndNeverOverwrites() {
			byte[] arrayRed=FakePracticeFiles.MakePicture(Color.Red);
			PracticeFiles.Get(PracticeFolder.EmailImages,"logo.png");
			PracticeFiles.Upload(PracticeFolder.EmailImages,"logo.png",arrayRed);
			PracticeFiles.Upload(PracticeFolder.EmailImages,"logo.png",arrayRed);//the same again is done already
			CollectionAssert.AreEqual(arrayRed,PracticeFiles.Get(PracticeFolder.EmailImages,"logo.png")!.Bytes,"it is there at once, though it was missing a moment ago");
			AssertCalls("","get EmailImages/logo.png missing","put EmailImages/logo.png","put EmailImages/logo.png");
			ApiException ex=Assert.Throws<ApiException>(() => PracticeFiles.Upload(PracticeFolder.EmailImages,"logo.png",FakePracticeFiles.MakePicture(Color.Blue)));
			Assert.IsTrue(PracticeFiles.IsNameInUse(ex));
			StringAssert.Contains(ex.Message,"another name");
			CollectionAssert.AreEqual(arrayRed,_files.Files["EmailImages/logo.png"]);
			StringAssert.Contains(Assert.Throws<ApiException>(() => PracticeFiles.Upload(PracticeFolder.EmailImages,"text.txt",arrayRed)).Message,"not a picture");
			StringAssert.Contains(Assert.Throws<ApiException>(() => PracticeFiles.Upload(PracticeFolder.EmailImages,"empty.png",Array.Empty<byte>())).Message,"empty");
			StringAssert.Contains(Assert.Throws<ApiException>(() => PracticeFiles.Upload(PracticeFolder.EmailImages,"large.png",new byte[1000*1000+1])).Message,"too large");
			Assert.AreEqual(1,_files.Files.Count);
		}

		[TestMethod]
		public void Upload_OfAChangedTemplate_GoesOverTheOneItWasMadeFrom_Only() {
			byte[] arrayOne={ 1,1 };
			byte[] arrayTwo={ 2,2 };
			_files.Files["LetterTemplates/recall.docx"]=arrayOne;
			PracticeFiles.Upload(PracticeFolder.LetterTemplates,"recall.docx",arrayTwo,PracticeFiles.GetSha256(arrayOne));
			CollectionAssert.AreEqual(arrayTwo,_files.Files["LetterTemplates/recall.docx"]);
			ApiException ex=Assert.Throws<ApiException>(() => PracticeFiles.Upload(PracticeFolder.LetterTemplates,"recall.docx",new byte[] { 3 },PracticeFiles.GetSha256(arrayOne)));
			Assert.AreEqual(PracticeFiles.CodeChanged,ex.Code);
			StringAssert.Contains(ex.Message,"Nothing was overwritten");
			CollectionAssert.AreEqual(arrayTwo,_files.Files["LetterTemplates/recall.docx"]);
		}
		#endregion New files

		#region Sheets, claim forms and e-mail
		private static Sheet MakeSheet(params string[] arrayNames) {
			return new Sheet { Width=800,Height=1000,SheetFields=arrayNames.Select(x => new SheetField { FieldType=SheetFieldType.Image,FieldName=x,FieldValue="",XPos=10,YPos=100,Width=40,Height=30,
				FontName="Arial",FontSize=10,GrowthBehavior=GrowthBehaviorEnum.None }).ToList() };
		}

		private static Color GetColorDrawn(SheetField sheetField) {
			using Bitmap bitmap=new Bitmap(100,200);
			using(Graphics graphics=Graphics.FromImage(bitmap)) {
				graphics.Clear(Color.White);
				//By name: the other kind of drawing, into a PDF, is a type that this suite doesn't know.
				typeof(SheetDrawingJob).GetMethod("DrawFieldImage")!.Invoke(new SheetDrawingJob(),new object?[] { sheetField,graphics,null,null });
			}
			return bitmap.GetPixel(30,115);
		}

		///<summary>All the pictures are fetched when the sheet is laid out, before anything is drawn; one that isn't there takes no room, as in the program's own folder.</summary>
		[TestMethod]
		public void Sheet_IsDrawnWithItsPictures_AndDrawingAsksNobody() {
			_files.Files["SheetImages/logo.png"]=FakePracticeFiles.MakePicture(Color.Red);
			_files.Files["SheetImages/text.png"]=new byte[] { 1,2,3 };
			Sheet sheet=MakeSheet("logo.png","gone.png","text.png","Patient Info.gif");
			SheetUtil.CalculateHeights(sheet);
			CollectionAssert.AreEqual(new[] { 30,0,30,30 },sheet.SheetFields.Select(x => x.Height).ToArray());
			AssertCalls("one wait for all","get SheetImages/logo.png","get SheetImages/gone.png missing","get SheetImages/text.png");
			Assert.AreEqual(1,_countWaits);
			Assert.AreEqual(Color.Red.ToArgb(),GetColorDrawn(sheet.SheetFields[0]).ToArgb());
			Assert.AreEqual(Color.White.ToArgb(),GetColorDrawn(sheet.SheetFields[2]).ToArgb(),"no picture: the field stays empty");
			sheet.SheetFields.RemoveAt(3);//the built-in picture would lie on the first one
			using(Bitmap bitmap=new Bitmap(100,200)) {
				using(Graphics graphics=Graphics.FromImage(bitmap)) {
					int yPosPrint=0;
					SheetPrinting.DrawImages(sheet,graphics,true,ref yPosPrint);
				}
				Assert.AreEqual(Color.Red.ToArgb(),bitmap.GetPixel(30,115).ToArgb(),"the window that fills the sheet");
			}
			AssertCalls("drawing");
			Assert.AreEqual(1,_countWaits);
		}

		///<summary>A sheet isn't laid out, and so not printed, as if it had no picture when only the answer is missing.</summary>
		[TestMethod]
		public void Sheet_WithoutAnAnswer_IsNotPrinted() {
			_files.Broken=(503,"database_unavailable");
			Assert.Throws<ApiException>(() => SheetUtil.CalculateHeights(MakeSheet("logo.png")));
			SheetUtil.CalculateHeights(MakeSheet("Patient Info.gif"));//built in
		}

		///<summary>Every print and every PDF lays the sheet out first. There a logo that cannot be read now stopped the statement, before the page could leave its place blank; and a logo that is gone from a signed form
		///had no place any more for the word that it is missing.</summary>
		[TestMethod]
		public void Sheet_WithAPictureThatCannotBeReadNow_IsLaidOut_AndASignedOneKeepsThePlaceOfOneThatIsGone() {
			int CountDrawn(Sheet sheet) {
				using Bitmap bitmap=new Bitmap(100,200);
				using Graphics graphics=Graphics.FromImage(bitmap);
				graphics.Clear(Color.White);
				//By name, as in GetColorDrawn.
				typeof(SheetDrawingJob).GetMethod("DrawFieldPicture")!.Invoke(new SheetDrawingJob(),new object?[] { sheet.SheetFields.Find(x => x.FieldType==SheetFieldType.Image),sheet,graphics,null });
				return Enumerable.Range(0,100*200).Count(x => bitmap.GetPixel(x%100,x/100).ToArgb()!=Color.White.ToArgb());
			}
			Sheet MakeSigned(string name) {
				Sheet sheet=MakeSheet(name);
				sheet.SheetFields.Add(new SheetField { FieldType=SheetFieldType.SigBox,FieldName="",FieldValue="0synthetic",XPos=10,YPos=300,Width=40,Height=30,FontName="Arial",FontSize=10 });
				return sheet;
			}
			int HeightOf(Sheet sheet) => sheet.SheetFields.Find(x => x.FieldType==SheetFieldType.Image)!.Height;
			Sheet sheetSignedGone=MakeSigned("gone.png");
			SheetUtil.CalculateHeights(sheetSignedGone);
			Assert.AreEqual(30,HeightOf(sheetSignedGone));
			Assert.AreNotEqual(0,CountDrawn(sheetSignedGone),"The word that it is missing.");
			//Laid out before it was signed, when the picture was gone already: nothing is missing of what was signed.
			sheetSignedGone.SheetFields.Find(x => x.FieldType==SheetFieldType.Image)!.Height=0;
			Assert.AreEqual(0,CountDrawn(sheetSignedGone));
			foreach((int status,string code) in new[] { (503,"store_unavailable"),(409,"file_damaged") }) {
				_files.Broken=(status,code);
				Sheet sheet=MakeSheet("logo.png");
				SheetUtil.CalculateHeights(sheet);
				Assert.AreEqual(30,HeightOf(sheet),"Its place stays.");
				Assert.AreEqual(0,CountDrawn(sheet),"Blank.");
				Sheet sheetSigned=MakeSigned("logo.png");
				SheetUtil.CalculateHeights(sheetSigned);
				if(code=="file_damaged") {
					Assert.AreNotEqual(0,CountDrawn(sheetSigned),"As good as gone: the word.");
					continue;
				}
				Assert.IsInstanceOfType<ApiException>(Assert.ThrowsExactly<System.Reflection.TargetInvocationException>(() => CountDrawn(sheetSigned)).InnerException);
			}
		}

		///<summary>Without the API too: images kept in the database have no folder, and the sheet was refused for a picture that is built in.</summary>
		[TestMethod]
		public void Sheet_WithTheBuiltInPicture_NeedsNoFolder() {
			foreach(bool isRouted in new[] { true,false }) {
				ApiRouting.FuncIsReadRoutedOverride=x => isRouted;
				Sheet sheet=MakeSheet(SheetPictures.PatientInfo);
				SheetUtil.CalculateHeights(sheet);
				Assert.AreEqual(30,sheet.SheetFields[0].Height);
				Assert.AreEqual("",StoredFiles.TryGetClinicSheetImagePath(SheetPictures.PatientInfo));
			}
			AssertCalls("nobody is asked");
		}

		[TestMethod]
		public void ClaimFormBackground_IsFetchedBeforehand() {
			_files.Files["ClaimForms/office.PNG"]=FakePracticeFiles.MakePicture(Color.Red);
			ClaimForm claimForm=new ClaimForm { Items=new List<ClaimFormItem> { new ClaimFormItem { ImageFileName="",FieldName="PatientID" },new ClaimFormItem { ImageFileName="office.PNG" },
				new ClaimFormItem { ImageFileName="ADA2006.gif" },new ClaimFormItem { ImageFileName=ClaimFormBackground.BuiltIn },new ClaimFormItem { ImageFileName="gone.jpg" } } };
			ClaimFormBackground.Load(claimForm);
			CollectionAssert.IsSubsetOf(new[] { "get ClaimForms/office.PNG","get ClaimForms/gone.jpg missing" },_files.ListCalls);
			Assert.IsFalse(_files.ListCalls.Any(x => x.Contains(ClaimFormBackground.BuiltIn)));
			_files.ListCalls.Clear();
			using Image image=ClaimFormBackground.Open(claimForm.Items[1])!;
			Assert.AreEqual(40,image.Width);
			Assert.IsNull(ClaimFormBackground.Open(claimForm.Items[4]));
			AssertCalls("printing");
		}

		[TestMethod]
		public void EmailPictures_ComeFromTheServer_AndGoOutByName() {
			byte[] arrayRed=FakePracticeFiles.MakePicture(Color.Red);
			_files.Files["EmailImages/logo.png"]=arrayRed;
			_files.Files["EmailImages/north/logo.png"]=FakePracticeFiles.MakePicture(Color.Blue);
			string html=MarkupEdit.TranslateToXhtml("[[img:logo.png]] [[img:north/logo.png]] [[img:other/logo.png]] [[img:gone.png]] [[img:https://example.com/a.png]]",canAggregate:false);
			List<string> listSources=System.Text.RegularExpressions.Regex.Matches(html,"src=\"([^\"]*)\"").Select(x => x.Groups[1].Value).ToList();
			CollectionAssert.AreEqual(arrayRed,File.ReadAllBytes(listSources[0]));
			CollectionAssert.AreEqual(_files.Files["EmailImages/north/logo.png"],File.ReadAllBytes(listSources[1]));
			CollectionAssert.AreEqual(arrayRed,File.ReadAllBytes(listSources[2]),"the one directly in the folder");
			CollectionAssert.AreEqual(new[] { "gone.png","https://example.com/a.png" },listSources.Skip(3).ToList());
			string names=EmailPictures.ToNames(html);
			StringAssert.Contains(names,"src=\"logo.png\"");
			StringAssert.Contains(names,"src=\"north/logo.png\"");
			OpenPmsDentalBusiness.EmailMessage emailMessage=new OpenPmsDentalBusiness.EmailMessage { HtmlType=EmailType.Html,BodyText="[[img:logo.png]][[img:gone.png]]",HtmlText="" };
			CollectionAssert.AreEqual(new[] { "gone.png" },EmailPictures.GetNotFound(emailMessage));
			StringAssert.Contains(EmailMessages.EmbedImages("<img src=\"logo.png\">"),Convert.ToBase64String(arrayRed));
			foreach(string path in listSources.Take(3)) {
				File.Delete(path);
			}
		}

		[TestMethod]
		public void MarkupPicture_IsThereOrNot() {
			_files.Files["EmailImages/plan.png"]=FakePracticeFiles.MakePicture(Color.Red);
			Assert.IsTrue(MarkupPictures.IsThere("plan.png",out string named));
			Assert.IsFalse(MarkupPictures.IsThere("gone.png",out named));
			Assert.AreEqual("gone.png",named);
			_files.Broken=(503,"store_unavailable");
			Assert.Throws<ApiException>(() => MarkupPictures.IsThere("other.png",out _));
		}
		#endregion Sheets, claim forms and e-mail

		#region Its size on a claim (also without the API)
		///<summary>A background whose name ends in capital letters, or in .jpeg or .png, was left out, in the setup and in print, and nobody was told.</summary>
		[TestMethod]
		public void ClaimFormBackground_HasItsSize_HoweverTheNameEnds() {
			using Bitmap bitmap=new Bitmap(300,150);
			bitmap.SetResolution(150,150);
			foreach(string name in new[] { "a.jpg","a.JPG","a.jpeg","a.png","a.PNG","a.tif" }) {
				Assert.AreEqual(new SizeF(200,100),ClaimFormBackground.GetSize(bitmap,new ClaimFormItem { ImageFileName=name,Width=850,Height=1100 }),name);
			}
			foreach(string name in new[] { "a.gif","a.GIF" }) {
				Assert.AreEqual(new SizeF(850,1100),ClaimFormBackground.GetSize(bitmap,new ClaimFormItem { ImageFileName=name,Width=850,Height=1100 }),name);
			}
			Assert.AreEqual(new SizeF(300,150),ClaimFormBackground.GetSize(bitmap,new ClaimFormItem { ImageFileName="a.EMF",Width=850,Height=1100 }));
		}
		#endregion Its size on a claim (also without the API)
	}
}
