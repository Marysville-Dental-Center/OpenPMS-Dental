// READS-RD6 (docs/port-notes/READS-RD6.md, section 19): Attach Images and the files of a claim's attachments through the OpenPMS API, compared with the same patient read from the scratch database and the
// images folder: the list with its folders, dates and teeth, and the files that the claim gets. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ClaimAttach=OpenPmsDentalBusiness.ClaimAttach;
using Claim=OpenPmsDentalBusiness.Claim;
using Document=OpenPmsDentalBusiness.Document;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClaimAttachReadTests {
		private const long CLAIM_NUM=8801;
		private static string _dbName="";
		private string _folderTemp="";
		private ImagesDb _imagesDb=null!;

		#region The practice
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsClaimAttach").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Connect(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_imagesDb=new ImagesDb(Path.Combine(_folderTemp,"Images"));
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			if(_folderTemp!="") {
				LocalWindowSizes.PathOverride=null;
				GC.Collect();
				GC.WaitForPendingFinalizers();//a bitmap can hold its file
				for(int i=0;Directory.Exists(_folderTemp);i++) {
					try {
						Directory.Delete(_folderTemp,recursive:true);
					}
					catch(Exception ex) when(i<20 && (ex is IOException || ex is UnauthorizedAccessException)) {
						Thread.Sleep(100);
					}
				}
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}
		#endregion The practice

		#region The rig
		private sealed class AttachRig:IDisposable {
			private readonly SynchronizationContext? _synchronizationContextWas=SynchronizationContext.Current;
			private readonly PatientsKit? _kit;
			private readonly ImagesPractice? _practice;
			///<summary>What uploadClaimAttach got.</summary>
			public readonly List<(JsonObject record,byte[] file)> ListGiven=new List<(JsonObject,byte[])>();
			///<summary>What getClaimAttachFile answers, by number.</summary>
			public readonly Dictionary<long,byte[]> DictFiles=new Dictionary<long,byte[]>();
			///<summary>Of the refusal in place of an upload's answer, "" for none.</summary>
			public string CodeRefused="";
			public string NameAnswered="";

			public AttachRig(ImagesDb imagesDb,bool isApi) {
				WindowsFormsSynchronizationContext.AutoInstall=false;//what an await comes back to, as inside the program's own message loop
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				ScratchDb.Connect(_dbName);
				if(isApi) {
					_kit=new PatientsKit();
					_practice=new ImagesPractice(_kit.Server,imagesDb.Read);
					byte[] bytesSmall=ImagesDb.MakePicture(100,100,Color.Teal);
					imagesDb.Read().Documents.ForEach(x => _practice.DictSmall["D"+x.DocNum]=bytesSmall);
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=_kit.Server.FuncRaw;
					_kit.Server.FuncRaw=x => AnswerFile(x)??funcRaw!(x);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Images || x==ApiArea.Claims;
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images || x==ApiArea.Claims;
				}
				Security.CurUser=null;//the kit's is not in the database
				Cache.Refresh(InvalidType.Security);
				Security.CurUser=Userods.GetFirstOrDefault(x => !x.IsHidden);
			}

			private static FakeRawAnswer MakeAnswer(int status,JsonObject jsonObject) {
				return new FakeRawAnswer { Status=status,ContentType=status<400 ? "application/json" : "application/problem+json",Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
			}

			private static FakeRawAnswer MakeProblem(int status,string code) {
				return MakeAnswer(status,new JsonObject { ["type"]="about:blank",["title"]="Not possible.",["status"]=status,["code"]=code });
			}

			private FakeRawAnswer? AnswerFile(RecordedRequest recordedRequest) {
				string path=recordedRequest.PathAndQuery.Split('?')[0];
				if(recordedRequest.Method=="POST" && path=="/api/v1/claimattaches/Files") {
					if(CodeRefused!="") {
						return MakeProblem(409,CodeRefused);
					}
					Dictionary<string,(string contentType,byte[] bytes)> dictParts=FakeCommApi.ParseMultipart(recordedRequest.GetHeader("Content-Type"),recordedRequest.BodyBytes);
					JsonObject record=JsonNode.Parse(Encoding.UTF8.GetString(dictParts["Attach"].bytes))!.AsObject();
					ListGiven.Add((record,dictParts["File"].bytes));
					string actualFileName=NameAnswered!="" ? NameAnswered : "Out/20260506_"+ListGiven.Count.ToString(CultureInfo.InvariantCulture)+Path.GetExtension((string)record["DisplayedFileName"]!);
					return MakeAnswer(200,new JsonObject { ["ActualFileName"]=actualFileName,["FileKey"]=record["FileKey"]!.DeepClone(),["Path"]="EmailAttachments/"+actualFileName,["Sha256"]=record["Sha256"]!.DeepClone(),
						["Size"]=dictParts["File"].bytes.Length });
				}
				string[] arrayParts=path.Split('/');
				if(recordedRequest.Method=="GET" && path.StartsWith("/api/v1/claimattaches/",StringComparison.Ordinal) && path.EndsWith("/File",StringComparison.Ordinal)) {
					return DictFiles.TryGetValue(long.Parse(arrayParts[4],CultureInfo.InvariantCulture),out byte[]? bytes)
						? bytes.Length==0 ? MakeProblem(404,"file_missing") : new FakeRawAnswer { Status=200,ContentType="application/octet-stream",Body=bytes } : MakeProblem(404,"not_found");
				}
				return null;
			}

			public static void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			///<summary>Attach Images far off the screen, with its list.</summary>
			public FormImageSelectClaimAttach Open(long patNum) {
				FormImageSelectClaimAttach formImageSelectClaimAttach=new FormImageSelectClaimAttach { PatNum=patNum,ClaimNum=CLAIM_NUM,CanAttachTxt=true,CanAttachPdf=true,IsTextAsPdf=true,
					StartPosition=FormStartPosition.Manual,Location=new Point(-6000,0),ShowInTaskbar=false };
				formImageSelectClaimAttach.Show();
				WaitUntil(() => GetPicker(formImageSelectClaimAttach).ListTiles.Count>0,"the list");
				return formImageSelectClaimAttach;
			}

			public static ThumbnailPicker GetPicker(FormImageSelectClaimAttach formImageSelectClaimAttach) {
				return WindowRig.Get<ThumbnailPicker>(formImageSelectClaimAttach,"thumbnailPicker");
			}

			public static void Attach(FormImageSelectClaimAttach formImageSelectClaimAttach,params Document[] arrayDocuments) {
				ThumbnailPicker thumbnailPicker=GetPicker(formImageSelectClaimAttach);
				thumbnailPicker.SetSelected(thumbnailPicker.ListTiles.Where(x => arrayDocuments.Any(y => y.DocNum==((Document)x.Tag!).DocNum)));
				WindowRig.Call(formImageSelectClaimAttach,"AttachSelected");
			}

			public void Dispose() {
				ApiRouting.FuncIsRoutedOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				_kit?.Dispose();
				SynchronizationContext.SetSynchronizationContext(_synchronizationContextWas);
				WindowsFormsSynchronizationContext.AutoInstall=true;
			}
		}

		private static void AssertSamePicture(byte[] arrayExpected,byte[] arrayActual,string what) {
			using MemoryStream memoryStreamExpected=new MemoryStream(arrayExpected);
			using MemoryStream memoryStreamActual=new MemoryStream(arrayActual);
			using Bitmap bitmapExpected=new Bitmap(memoryStreamExpected);
			using Bitmap bitmapActual=new Bitmap(memoryStreamActual);
			Assert.AreEqual(bitmapExpected.Size,bitmapActual.Size,what);
			for(int x=0;x<bitmapExpected.Width;x++) {
				for(int y=0;y<bitmapExpected.Height;y++) {
					if(bitmapExpected.GetPixel(x,y)!=bitmapActual.GetPixel(x,y)) {
						Assert.Fail(what+": pixel "+x+","+y+" is "+bitmapActual.GetPixel(x,y)+", expected "+bitmapExpected.GetPixel(x,y));
					}
				}
			}
		}
		#endregion The rig

		#region Attach Images
		///<summary>The folders in their order, and of each image its date and its teeth, also those of its place in a mount.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheList_IsTheSame_FromTheDatabase_AndFromTheApi() {
			DataCore.NonQ("UPDATE mountitem SET ToothNumbers='30,31' WHERE MountItemNum="+POut.Long(_imagesDb.MountItems[0].MountItemNum));
			WindowRig.Run(() => {
				List<string>[] arrayTiles=new List<string>[2];
				foreach(bool isApi in new[] { false,true }) {
					using AttachRig attachRig=new AttachRig(_imagesDb,isApi);
					using FormImageSelectClaimAttach formImageSelectClaimAttach=attachRig.Open(_imagesDb.Anna.PatNum);
					arrayTiles[isApi ? 1 : 0]=AttachRig.GetPicker(formImageSelectClaimAttach).ListTiles.Select(x => ((Document)x.Tag!).DocNum+" "+x.Line1+" "+x.Line2).ToList();
					formImageSelectClaimAttach.Close();
				}
				Assert.AreEqual(string.Join("\n",arrayTiles[0]),string.Join("\n",arrayTiles[1]));
				Assert.IsTrue(arrayTiles[0].Exists(x => x.EndsWith("30,31",StringComparison.Ordinal)),string.Join("\n",arrayTiles[0]));
			});
		}

		///<summary>As the Images module shows them: one cropped, turned, mirrored and brightened, one as it is; a text as a PDF.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void WhatIsAttached_IsTheSame_AndIsGivenToTheApi() {
			WindowRig.Run(() => {
				List<(string name,byte[] file)>[] arrayFiles=new[] { new List<(string,byte[])>(),new List<(string,byte[])>() };
				string folderAttach=EmailAttaches.GetAttachPath();
				foreach(bool isApi in new[] { false,true }) {
					using AttachRig attachRig=new AttachRig(_imagesDb,isApi);
					using FormImageSelectClaimAttach formImageSelectClaimAttach=attachRig.Open(_imagesDb.Anna.PatNum);
					int countFilesBefore=Directory.GetFiles(folderAttach).Length;
					AttachRig.Attach(formImageSelectClaimAttach,_imagesDb.Photo,_imagesDb.Original,_imagesDb.Text);
					Assert.AreEqual(3,formImageSelectClaimAttach.ListAttached.Count);
					foreach(FormImageSelectClaimAttach.AttachedPicture attachedPicture in formImageSelectClaimAttach.ListAttached) {
						arrayFiles[isApi ? 1 : 0].Add((attachedPicture.ClaimAttach.DisplayedFileName+" "+attachedPicture.ImgType+" "+Path.GetExtension(attachedPicture.ClaimAttach.ActualFileName),
							isApi ? attachedPicture.FileBytes : File.ReadAllBytes(Path.Combine(folderAttach,attachedPicture.ClaimAttach.ActualFileName))));
					}
					Assert.AreEqual(isApi ? countFilesBefore : countFilesBefore+3,Directory.GetFiles(folderAttach).Length,"The folder is not used beside the API.");
					if(isApi) {
						CollectionAssert.AreEqual(formImageSelectClaimAttach.ListAttached.Select(x => x.FileBytes.Length).ToArray(),attachRig.ListGiven.Select(x => x.file.Length).ToArray());
						Assert.IsTrue(attachRig.ListGiven.TrueForAll(x => (long)x.record["ClaimNum"]! ==CLAIM_NUM));
					}
				}
				CollectionAssert.AreEqual(arrayFiles[0].Select(x => x.name).ToArray(),arrayFiles[1].Select(x => x.name).ToArray());
				for(int i=0;i<3;i++) {
					if(arrayFiles[0][i].name.EndsWith(".pdf",StringComparison.Ordinal)) {
						Assert.AreEqual("%PDF",Encoding.ASCII.GetString(arrayFiles[1][i].file,0,4));
						continue;
					}
					AssertSamePicture(arrayFiles[0][i].file,arrayFiles[1][i].file,arrayFiles[0][i].name);
				}
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ARefusedFile_IsSaid_AndNotAttached() {
			List<string> listMessages=WindowRig.Run(() => {
				using AttachRig attachRig=new AttachRig(_imagesDb,isApi:true) { CodeRefused="files_not_accepted" };
				using FormImageSelectClaimAttach formImageSelectClaimAttach=attachRig.Open(_imagesDb.Anna.PatNum);
				AttachRig.Attach(formImageSelectClaimAttach,_imagesDb.Original,_imagesDb.Missing);
				Assert.AreEqual(0,formImageSelectClaimAttach.ListAttached.Count);
			});
			Assert.AreEqual(2,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.Exists(x => x.Contains("The file could not be stored, so it was not attached.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.Exists(x => x.Contains("The file of this image cannot be found.",StringComparison.Ordinal)),string.Join(" | ",listMessages));
		}
		#endregion Attach Images

		#region The files
		[TestMethod]
		public void AFileIsGiven_WithItsOwnEnding_AndOnlyAPlainNameIsTaken() {
			using AttachRig attachRig=new AttachRig(_imagesDb,isApi:true);
			byte[] bytes=new byte[] { 1,2,3 };
			Assert.AreEqual("Out/20260506_1.jpg",ClaimAttachStore.Give(CLAIM_NUM,"Scan 1.dcm",".jpg",bytes,Guid.NewGuid()));
			Assert.AreEqual("Scan 1.jpg",(string?)attachRig.ListGiven[0].record["DisplayedFileName"]);
			CollectionAssert.AreEqual(bytes,attachRig.ListGiven[0].file);
			foreach(string name in new[] { "../evil.jpg","Out/../../evil.jpg","C:/evil.jpg","" }) {
				attachRig.NameAnswered=name=="" ? " " : name;
				Assert.ThrowsExactly<ApiException>(() => ClaimAttachStore.Give(CLAIM_NUM,"Scan.jpg",".jpg",bytes,Guid.NewGuid()),name);
			}
			Assert.AreEqual("attachment.pdf",ClaimAttachStore.MakeName(" ",".pdf"));
			Assert.AreEqual(255,ClaimAttachStore.MakeName(new string('n',300)+".pdf",".pdf").Length);
		}

		///<summary>A claim's attachments have new numbers after each save.</summary>
		[TestMethod]
		public void AnAttachment_IsFoundAgain_AfterTheClaimWasSaved() {
			using AttachRig attachRig=new AttachRig(_imagesDb,isApi:true);
			attachRig.DictFiles[12]=new byte[] { 7,8 };
			attachRig.DictFiles[13]=Array.Empty<byte>();
			int countReads=0;
			Claim? GetClaim(long claimNum) {
				countReads++;
				return new Claim { ClaimNum=claimNum,Attachments=new List<ClaimAttach> { new ClaimAttach { ClaimAttachNum=11,ActualFileName="Out/a.png" },new ClaimAttach { ClaimAttachNum=12,ActualFileName="Out/b.png" } } };
			}
			string? Copy(long claimAttachNum,string name) => ClaimAttachStore.MakeCopy(CLAIM_NUM,new ClaimAttach { ClaimAttachNum=claimAttachNum,ActualFileName=name },GetClaim);
			foreach((long claimAttachNum,int reads) in new[] { (12L,0),(5L,1),(0L,1) }) {
				countReads=0;
				string path=Copy(claimAttachNum,"Out/b.png")!;
				try {
					Assert.AreEqual(".png",Path.GetExtension(path));
					CollectionAssert.AreEqual(new byte[] { 7,8 },File.ReadAllBytes(path));
				}
				finally {
					File.Delete(path);
				}
				Assert.AreEqual(reads,countReads,"Number "+claimAttachNum);
			}
			Assert.IsNull(Copy(13,"Out/c.png"),"The file is missing.");
			Assert.IsNull(Copy(5,"Out/gone.png"),"The claim has it no more.");
		}
		#endregion The files
	}
}
