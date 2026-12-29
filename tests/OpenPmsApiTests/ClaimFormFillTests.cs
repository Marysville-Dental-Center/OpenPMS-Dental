// READS-RD6 (docs/port-notes/READS-RD6.md, part 2): a claim's form filled by the OpenPMS API, with a scratch database and the stand-in of the API: the paper is the same, filled by either; several claims are one
// question; what is refused is said. Nothing is printed. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ClaimForm=OpenPmsDentalBusiness.ClaimForm;
using ClaimFormItem=OpenPmsDentalBusiness.ClaimFormItem;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimFormFillTests {
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static ClaimEditDb _claimEditDb=null!;
		private static long _claimFormNum;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsClaimForm").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_claimEditDb=ClaimEditDb.Fill();
			//One line for a procedure, so a claim with two is two pages
			_claimFormNum=Crud.ClaimFormCrud.Insert(new ClaimForm { Description="Sample form",FontName="Arial",FontSize=9,PrintImages=true,OffsetX=3,OffsetY=-2,Width=850,Height=1100 });
			(string fieldName,string formatString,string image)[] arrayItems=new[] { ("","","1500_02_12.gif"),("PatientLastFirst","",""),("PatientDOB","MM/dd/yyyy",""),("SubscrID","",""),("P1Date","MM/dd/yyyy",""),("P1Code","",""),
				("P1Fee","",""),("TotalFee","",""),("FixedText","Sample text",""),("NoSuchField","","") };
			for(int i=0;i<arrayItems.Length;i++) {
				bool isImage=arrayItems[i].image!="";
				Crud.ClaimFormItemCrud.Insert(new ClaimFormItem { ClaimFormNum=_claimFormNum,FieldName=arrayItems[i].fieldName,FormatString=arrayItems[i].formatString,ImageFileName=arrayItems[i].image,
					XPos=isImage ? 0 : 200,YPos=isImage ? 0 : 60+i*40,Width=isImage ? 850 : 300,Height=isImage ? 1100 : 20 });
			}
			foreach(long claimNum in new[] { _claimEditDb.ClaimNumSent,_claimEditDb.ClaimNumSecond }) {
				DataCore.NonQ("UPDATE claim SET ClaimForm="+_claimFormNum+" WHERE ClaimNum="+claimNum);
			}
			Cache.Refresh(InvalidType.ClaimForms);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			OpenPmsDentalBusiness.Api.PracticeClock.FuncGetPracticeTimeOverride=null;
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			ClaimWindowRig.UsePracticeTime();
		}
		#endregion The practice

		#region The rig
		private sealed class NoScreen:ScreenPractice {
			public NoScreen(FakeApiServer fakeApiServer):base(fakeApiServer) { }

			protected override bool IsOfScreen(string path) => false;

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) => null;
		}

		private sealed class PrintRig:ClaimWindowRig {
			///<summary>What fillClaimForms answers of a claim: the texts of its pages. One that is not here is refused.</summary>
			public readonly Dictionary<long,List<string[]>> DictPages=new Dictionary<long,List<string[]>>();
			public string ReasonRefused="not_found";
			///<summary>More claims in one question are too large.</summary>
			public int ClaimsMost=200;
			public volatile bool IsLogDown;
			public readonly List<string> ListBodies=new List<string>();
			///<summary>The answer has the form's items in the order of their numbers, and somebody put the picture on the form last.</summary>
			public bool IsPictureLast;
			public volatile ManualResetEventSlim? HoldFill;

			public PrintRig(bool isApi):base(_dbName,isApi) {
				if(isApi) {
					Route(x => new NoScreen(x));
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=Kit!.Server.FuncRaw;
					Kit.Server.FuncRaw=x => Answer(x)??funcRaw?.Invoke(x);
				}
				SignIn();
			}

			private static FakeRawAnswer MakeProblem(int status,string code) {
				return new FakeRawAnswer { Status=status,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="Sample refusal.",["status"]=status,["code"]=code }.ToJsonString()) };
			}

			private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
				bool isLog=recordedRequest.PathAndQuery.EndsWith("/LogForm",StringComparison.Ordinal);
				if(!isLog && !recordedRequest.PathAndQuery.EndsWith("/claims/FillForms",StringComparison.Ordinal)) {
					return null;
				}
				lock(ListBodies) {
					ListBodies.Add(recordedRequest.Body);
				}
				if(isLog) {
					return IsLogDown ? MakeProblem(403,"forbidden") : new FakeRawAnswer { Status=204,Body=Array.Empty<byte>() };
				}
				HoldFill?.Wait(TimeSpan.FromSeconds(20));
				List<long> listClaimNums=JsonNode.Parse(recordedRequest.Body)!["ClaimNums"]!.AsArray().Select(x => (long)x!).ToList();
				if(listClaimNums.Count>ClaimsMost) {
					return MakeProblem(422,"too_large");
				}
				return new FakeRawAnswer { Status=200,Body=Encoding.UTF8.GetBytes(MakeAnswer(listClaimNums,DictPages,ReasonRefused,IsPictureLast).ToJsonString()) };
			}

			public FormClaimPrint MakeWindow(long claimNum) {
				return new FormClaimPrint { ClaimNum=claimNum,PatNum=_claimEditDb.Family.Anna.PatNum,DateService=new DateTime(2026,11,3) };
			}
		}

		private static JsonObject MakeAnswer(List<long> listClaimNums,Dictionary<long,List<string[]>> dictPages,string reason="not_found",bool isPictureLast=false) {
			ClaimForm claimForm=ClaimForms.GetClaimForm(_claimFormNum);
			JsonArray arrayItems=new JsonArray(claimForm.Items.OrderBy(x => isPictureLast && x.ImageFileName!="").Select(x => (JsonNode)new JsonObject { ["ClaimFormItemNum"]=x.ClaimFormItemNum,["ClaimFormNum"]=x.ClaimFormNum,["ImageFileName"]=x.ImageFileName,
				["FieldName"]=x.FieldName,["FormatString"]=x.FormatString,["XPos"]=x.XPos,["YPos"]=x.YPos,["Width"]=x.Width,["Height"]=x.Height }).ToArray());
			JsonObject jsonObjectForm=new JsonObject { ["ClaimFormNum"]=claimForm.ClaimFormNum,["Description"]=claimForm.Description,["IsHidden"]=false,["FontName"]=claimForm.FontName,["FontSize"]=claimForm.FontSize,
				["UniqueID"]="",["PrintImages"]=claimForm.PrintImages,["OffsetX"]=claimForm.OffsetX,["OffsetY"]=claimForm.OffsetY,["Width"]=claimForm.Width,["Height"]=claimForm.Height,["Items"]=arrayItems };
			return new JsonObject {
				["Forms"]=new JsonArray(jsonObjectForm),
				["Claims"]=new JsonArray(listClaimNums.Where(dictPages.ContainsKey).Select(x => (JsonNode)new JsonObject { ["ClaimNum"]=x,["PatNum"]=1,["ClaimFormNum"]=_claimFormNum,
					["Pages"]=new JsonArray(dictPages[x].Select(y => (JsonNode)new JsonArray(y.Select(z => (JsonNode)z).ToArray())).ToArray()) }).ToArray()),
				["Refused"]=new JsonArray(listClaimNums.Where(x => !dictPages.ContainsKey(x)).Select(x => (JsonNode)new JsonObject { ["ClaimNum"]=x,["Reason"]=reason }).ToArray()),
			};
		}

		private static T Invoke<T>(object window,string method,params object[] args) {
			return (T)window.GetType().GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)!.Invoke(window,args)!;
		}

		///<summary>The pages as they go to the printer, with the texts that were drawn on each.</summary>
		private static List<(Bitmap bitmap,string[] texts)> DrawPages(FormClaimPrint formClaimPrint) {
			List<(Bitmap,string[])> listPages=new List<(Bitmap,string[])>();
			while(true) {
				Bitmap bitmap=new Bitmap(850,1100);
				using Graphics g=Graphics.FromImage(bitmap);
				g.Clear(Color.White);
				PrintPageEventArgs printPageEventArgs=new PrintPageEventArgs(g,new Rectangle(0,0,850,1100),new Rectangle(0,0,850,1100),new PageSettings());
				formClaimPrint.GetType().GetMethod("pd2_PrintPage",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formClaimPrint,new object[] { formClaimPrint,printPageEventArgs });
				listPages.Add((bitmap,WindowRig.Get<string[]>(formClaimPrint,"_stringArrayDisplay").Select(x => x??"").ToArray()));
				if(!printPageEventArgs.HasMorePages) {
					return listPages;
				}
				Assert.IsTrue(listPages.Count<10,"It does not end.");
			}
		}

		private static List<(Bitmap bitmap,string[] texts)> DrawFromDatabase(long claimNum) {
			using PrintRig printRig=new PrintRig(isApi:false);
			using FormClaimPrint formClaimPrint=printRig.MakeWindow(claimNum);
			return DrawPages(formClaimPrint);
		}
		#endregion The rig

		///<summary>Two pages, with a picture, a date, amounts at the right, a fixed text and a field that is not known. Read through the API nothing is asked of the database.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePaper_IsTheSame_FilledByTheProgram_AndByTheApi() {
			WindowRig.Run(() => {
				List<(Bitmap bitmap,string[] texts)> listPagesDb=DrawFromDatabase(_claimEditDb.ClaimNumSent);
				Assert.AreEqual(2,listPagesDb.Count);
				StringAssert.Contains(string.Join("|",listPagesDb[0].texts),"180.00");
				StringAssert.Contains(string.Join("|",listPagesDb[1].texts),"1100.00");
				using PrintRig printRig=new PrintRig(isApi:true);
				printRig.DictPages[_claimEditDb.ClaimNumSent]=listPagesDb.Select(x => x.texts).ToList();
				using FormClaimPrint formClaimPrint=printRig.MakeWindow(_claimEditDb.ClaimNumSent);
				List<(Bitmap bitmap,string[] texts)> listPages=new List<(Bitmap,string[])>();
				List<string> listCommands=ClaimWindowRig.Listen(() => {
					Assert.IsTrue(Invoke<bool>(formClaimPrint,"Reads_FillToPrint"));
					listPages=DrawPages(formClaimPrint);
				});
				Assert.AreEqual(0,listCommands.Count,string.Join("\n",listCommands));
				Assert.AreEqual(2,listPages.Count);
				for(int i=0;i<2;i++) {
					CollectionAssert.AreEqual(listPagesDb[i].texts,listPages[i].texts);
					Assert.AreEqual("",ClaimWindowRig.Compare(listPagesDb[i].bitmap,listPages[i].bitmap),"Page "+i);
				}
				CollectionAssert.AreEqual(new[] { "POST /claims/FillForms" },printRig.TakeCalls());
			});
		}

		///<summary>No text is under a picture that stands later in the form.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePicturesAreDrawnFirst_WhenTheApiFills() {
			WindowRig.Run(() => {
				ClaimForm claimForm=new ClaimForm { Items=new List<ClaimFormItem> { new ClaimFormItem { ImageFileName="" },new ClaimFormItem { ImageFileName="b.gif" },new ClaimFormItem { ImageFileName="" },
					new ClaimFormItem { ImageFileName="a.gif" } } };
				foreach((bool isApi,int[] order) in new[] { (false,new[] { 0,1,2,3 }),(true,new[] { 1,3,0,2 }) }) {
					using PrintRig printRig=new PrintRig(isApi);
					using FormClaimPrint formClaimPrint=printRig.MakeWindow(1);
					formClaimPrint.ClaimFormCur=claimForm;
					CollectionAssert.AreEqual(order,Invoke<int[]>(formClaimPrint,"GetDrawingOrder"));
				}
			});
		}

		///<summary>The same paper, whatever number the picture has: drawn in the order of the answer it would lie over every text.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void APictureThatComesLastInTheAnswer_LiesUnderTheTexts() {
			WindowRig.Run(() => {
				List<(Bitmap bitmap,string[] texts)> listPagesDb=DrawFromDatabase(_claimEditDb.ClaimNumSent);
				using PrintRig printRig=new PrintRig(isApi:true) { IsPictureLast=true };
				List<ClaimFormItem> listItems=ClaimForms.GetClaimForm(_claimFormNum).Items;
				int[] arrayPlaces=Enumerable.Range(0,listItems.Count).OrderBy(x => listItems[x].ImageFileName!="").ToArray();
				Assert.AreNotEqual(arrayPlaces.Length-1,Array.FindIndex(listItems.ToArray(),x => x.ImageFileName!=""),"It is not last in the program's own list.");
				printRig.DictPages[_claimEditDb.ClaimNumSent]=listPagesDb.Select(x => arrayPlaces.Select(y => x.texts[y]).ToArray()).ToList();
				using FormClaimPrint formClaimPrint=printRig.MakeWindow(_claimEditDb.ClaimNumSent);
				Assert.IsTrue(Invoke<bool>(formClaimPrint,"Reads_FillToPrint"));
				Assert.AreNotEqual("",formClaimPrint.ClaimFormCur.Items.Last().ImageFileName);
				List<(Bitmap bitmap,string[] texts)> listPages=DrawPages(formClaimPrint);
				for(int i=0;i<listPagesDb.Count;i++) {
					Assert.AreEqual("",ClaimWindowRig.Compare(listPagesDb[i].bitmap,listPages[i].bitmap),"Page "+i);
				}
			});
		}

		///<summary>Insurance Claims' Print, and that of the next insurance question.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void SeveralClaims_AreOneQuestion_AndEachIsDrawnWithItsOwn() {
			WindowRig.Run(() => {
				using PrintRig printRig=new PrintRig(isApi:true);
				int count=ClaimForms.GetClaimForm(_claimFormNum).Items.Count;
				string[] MakePage(string text) => Enumerable.Repeat(text,count).ToArray();
				printRig.DictPages[5]=new List<string[]> { MakePage("five") };
				printRig.DictPages[7]=new List<string[]> { MakePage("seven"),MakePage("seven more") };
				Assert.IsTrue(FormClaimPrint.TryReadAll(new long[] { 5,7,5 },out Dictionary<long,ClaimFormFilledIn> dictionaryFilled));
				Assert.AreEqual("{\"ClaimNums\":[5,7]}",printRig.ListBodies.Single());
				using FormClaimPrint formClaimPrint=printRig.MakeWindow(5);
				foreach((long claimNum,string texts) in new[] { (5L,"five"),(7L,"seven,seven more") }) {
					formClaimPrint.ClaimNum=claimNum;
					formClaimPrint.ClaimFormCur=null;
					formClaimPrint.SetFilledIn(dictionaryFilled);
					WindowRig.Set(formClaimPrint,"_pagesPrinted",0);
					Assert.IsTrue(Invoke<bool>(formClaimPrint,"Reads_FillToPrint"));
					Assert.AreEqual(texts,string.Join(",",DrawPages(formClaimPrint).Select(x => x.texts[0])));
				}
				Assert.AreEqual(1,printRig.ListBodies.Count,"Nothing is asked again.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void MoreClaimsThanFitInAnAnswer_AreAskedForInParts() {
			WindowRig.Run(() => {
				using PrintRig printRig=new PrintRig(isApi:true) { ClaimsMost=2 };
				Dictionary<long,ClaimFormFilledIn> dictionaryFilled=ClaimFormFills.Read(Enumerable.Range(1,5).Select(x => (long)x));
				CollectionAssert.AreEquivalent(new long[] { 1,2,3,4,5 },dictionaryFilled.Keys.ToArray());
				Assert.IsTrue(dictionaryFilled.Values.All(x => x.TextRefused!=""));
			});
		}

		///<summary>Of each reason its own words; nothing is printed, and nothing is asked of the database.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AClaimThatCannotBeFilled_IsSaid_AndNotPrinted() {
			foreach((string reason,string text) in new[] { ("not_found","deleted"),("patient_gone",Claims.MESSAGE_PATIENT_GONE),("no_claim_form","no claim form"),("something_new","cannot fill") }) {
				List<string> listShown=WindowRig.Run(() => {
					using PrintRig printRig=new PrintRig(isApi:true) { ReasonRefused=reason };
					using FormClaimPrint formClaimPrint=printRig.MakeWindow(5);
					Assert.IsFalse(Invoke<bool>(formClaimPrint,"Reads_FillToPrint"));
				});
				Assert.AreEqual(1,listShown.Count,reason);
				StringAssert.Contains(listShown[0],text);
			}
		}

		[TestMethod]
		[Timeout(180000)]
		public void TheApiRefuses_IsSaid_AndNotPrinted() {
			List<string> listShown=WindowRig.Run(() => {
				using PrintRig printRig=new PrintRig(isApi:true) { ClaimsMost=0 };
				using FormClaimPrint formClaimPrint=printRig.MakeWindow(5);
				Assert.IsFalse(Invoke<bool>(formClaimPrint,"Reads_FillToPrint"));
			});
			Assert.AreEqual(1,listShown.Count);
			StringAssert.Contains(listShown[0],"The claim form cannot be printed now.");
			StringAssert.Contains(listShown[0],"Sample refusal.");
		}

		///<summary>The window comes at once; Print waits for the form.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ThePreview_ShowsItWhenItIsThere_AndClosesWhenItCannot() {
			WindowRig.Run(() => {
				using PrintRig printRig=new PrintRig(isApi:true) { HoldFill=new ManualResetEventSlim() };
				printRig.DictPages[5]=new List<string[]> { Enumerable.Repeat("five",ClaimForms.GetClaimForm(_claimFormNum).Items.Count).ToArray() };
				FormClaimPrint formClaimPrint=printRig.MakeWindow(5);
				Show(printRig,formClaimPrint);
				printRig.Pump(300);
				Assert.IsFalse(WindowRig.Get<Control>(formClaimPrint,"butPrint").Enabled);
				printRig.HoldFill.Set();
				printRig.WaitUntil(() => WindowRig.Get<Control>(formClaimPrint,"butPrint").Enabled,"the form");
				Assert.AreEqual(_claimFormNum,formClaimPrint.ClaimFormCur.ClaimFormNum);
			});
			DialogResult dialogResult=DialogResult.None;
			List<string> listShown=WindowRig.Run(() => {
				using PrintRig printRig=new PrintRig(isApi:true);
				FormClaimPrint formClaimPrint=printRig.MakeWindow(6);
				Show(printRig,formClaimPrint);
				printRig.WaitUntil(() => formClaimPrint.DialogResult!=DialogResult.None,"it closes");
				dialogResult=formClaimPrint.DialogResult;
			});
			Assert.AreEqual(DialogResult.Cancel,dialogResult);
			StringAssert.Contains(listShown.Single(),"deleted");
		}

		private static void Show(PrintRig printRig,FormClaimPrint formClaimPrint) {
			printRig.WindowShown=formClaimPrint;
			formClaimPrint.StartPosition=FormStartPosition.Manual;
			formClaimPrint.Location=new Point(-6000,0);
			formClaimPrint.ShowInTaskbar=false;
			formClaimPrint.Show();
		}

		///<summary>For a print the paper is out, so a log that cannot be written stops nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatWasMadeOfIt_GoesToTheSecurityLog_AndAFailureStopsNothing() {
			WindowRig.Run(() => {
				using PrintRig printRig=new PrintRig(isApi:true);
				ClaimFormFills.LogOutput(5,ClaimFormOutput.PrintedFromPreview);
				ClaimFormFills.LogOutput(5,ClaimFormOutput.Printed,new DateTime(2026,11,5,9,30,0));
				CollectionAssert.AreEqual(new[] { "POST /claims/5/LogForm","POST /claims/5/LogForm" },printRig.TakeCalls());
				Assert.AreEqual("{\"Kind\":\"PrintedFromPreview\"}",printRig.ListBodies[0]);
				JsonNode jsonNode=JsonNode.Parse(printRig.ListBodies[1])!;
				Assert.AreEqual("Printed",(string?)jsonNode["Kind"]);
				Assert.AreEqual(new DateTimeOffset(new DateTime(2026,11,5,9,30,0,DateTimeKind.Local)),DateTimeOffset.Parse((string)jsonNode["SecDateTEdit"]!,System.Globalization.CultureInfo.InvariantCulture));
				printRig.IsLogDown=true;
				ClaimFormFills.LogOutput(5,ClaimFormOutput.Previewed);
			});
		}

		///<summary>A page with a text too few would be drawn wrong; a claim that is not answered must not be taken for one without pages.</summary>
		[TestMethod]
		public void ABrokenAnswer_IsRefused() {
			ScratchDb.Connect(_dbName);
			int count=ClaimForms.GetClaimForm(_claimFormNum).Items.Count;
			ClaimFormFilledIn Read(JsonObject jsonObject) => new ClaimFormsAnswer(new long[] { 5 },jsonObject).ListClaims.Single();
			JsonObject Make() => MakeAnswer(new List<long> { 5 },new Dictionary<long,List<string[]>> { [5]=new List<string[]> { Enumerable.Repeat("Sample",count).ToArray() } });
			Assert.AreEqual("Sample",Read(Make()).ListPages.Single()[0]);
			foreach((string what,Action<JsonObject> action) in new (string,Action<JsonObject>)[] {
				("no forms",x => x.Remove("Forms")),("no claims",x => x.Remove("Claims")),("no refusals",x => x.Remove("Refused")),("not answered",x => x["Claims"]=new JsonArray()),
				("another form",x => x["Claims"]![0]!["ClaimFormNum"]=99999),("no pages",x => x["Claims"]![0]!["Pages"]=new JsonArray()),("a text too few",x => x["Claims"]![0]!["Pages"]![0]!.AsArray().RemoveAt(0)),
				("a text is null",x => x["Claims"]![0]!["Pages"]![0]![0]=null),("no place",x => x["Forms"]![0]!["Items"]![0]!.AsObject().Remove("XPos")),
				("no font",x => x["Forms"]![0]!.AsObject().Remove("FontName")) }) {
				JsonObject jsonObject=Make();
				action(jsonObject);
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => Read(jsonObject),what);
				Assert.IsFalse(apiException.Message.Contains("Sample",StringComparison.Ordinal),what);
			}
		}
	}
}
