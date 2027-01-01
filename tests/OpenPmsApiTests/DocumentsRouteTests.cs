// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.1 to 3.4, 4.1 and section 11): files and documents through the OpenPMS API: a new file with all its fields in one save, that
// is there once however often it is sent, each gesture with its reason and its own columns, what somebody else changed, signing, and delete. No database exists in this suite,
// so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DocumentsRouteTests {
		private static readonly byte[] _arrayFile=Encoding.UTF8.GetBytes("A synthetic picture.");
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,0);
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			_kit.Api.Documents["/documents/Store"]=new JsonObject { ["Kind"]="Folder",["AcceptsFiles"]=true,["MaxFileBytes"]=100 };
			_kit.Api.Serve(ApiOperations.UploadDocumentFile,call => new JsonObject { ["PatNum"]=11,["Folder"]="S/SampleJane11",["FileName"]="File_1.pdf",
				["Path"]="S/SampleJane11/File_1.pdf",["FileKey"]=call.Body["FileKey"]!.DeepClone(),["Size"]=20,["Sha256"]=call.Body["Sha256"]!.DeepClone() });
			_kit.Api.Serve(ApiOperations.CreateDocument,call => {
				JsonObject document=FormsKit.ToJson(new B.Document { DocNum=81 });
				FormsKit.Take(document,call.Body);
				return document;
			});
			_kit.Api.Serve(ApiOperations.DiscardDocumentFile,call => null);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.Document NewDocument() {
			return new B.Document { PatNum=11,FileName=".pdf",DateCreated=_dateTime,DocCategory=5,ImgType=B.ImageType.Document,Description="Letter",ToothNumbers="3" };
		}

		///<summary>Document 81 as the API has it.</summary>
		private B.Document Stored(Action<B.Document>? action=null) {
			B.Document document=new B.Document { DocNum=81,PatNum=11,FileName="File_1.jpg",DateCreated=_dateTime,DocCategory=5,ImgType=B.ImageType.Photo,Description="Face",
				ToothNumbers="",Note="",Signature="",ExternalGUID="",OcrResponseData="",RawBase64="",Thumbnail="",ChartLetterHash="" };
			action?.Invoke(document);
			_kit.Api.Documents["/documents/81"]=FormsKit.ToJson(document);
			_kit.Api.Serve(ApiOperations.UpdateDocument,call => {
				JsonObject stored=_kit.Api.Documents["/documents/81"];
				FormsKit.Take(stored,call.Body);
				return stored.DeepClone();
			},call => "/documents/81");
			return document;
		}

		#region New
		[TestMethod]
		public void ANewDocument_IsItsFile_ThenItsRecordWithEveryField() {
			B.Document document=DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile));
			JsonObject record=_kit.GetBody();
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents");
			CollectionAssert.AreEqual(_arrayFile,_kit.Api.ListFiles.Single().file);
			JsonObject file=_kit.Api.ListFiles.Single().body;
			string sha256=Convert.ToHexString(SHA256.HashData(_arrayFile)).ToLowerInvariant();
			Assert.AreEqual("11 .pdf "+sha256,file["PatNum"]+" "+file["Extension"]+" "+file["Sha256"]);
			Assert.AreEqual("File_1.pdf 5 Letter 3 Document "+sha256,record["FileName"]+" "+record["DocCategory"]+" "+record["Description"]+" "+record["ToothNumbers"]+" "
				+record["ImgType"]+" "+record["Sha256"]);
			Assert.AreEqual("81 File_1.pdf Letter 3",document.DocNum+" "+document.FileName+" "+document.Description+" "+document.ToothNumbers);
			Assert.AreEqual("",document.RawBase64);
			//The store's limit is read once in a session.
			DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile));
			_kit.AssertRequests("POST /documents/Files","POST /documents");
		}

		///<summary>The file is sent from the disk, and what the store cannot take is not sent at all.</summary>
		[TestMethod]
		public void AFileOnDisk_IsSentAsItIs_AndOneThatIsTooLargeIsRefusedBefore() {
			string path=Path.Combine(Path.GetTempPath(),"opms-image-"+Guid.NewGuid().ToString("N")+".pdf");
			try {
				File.WriteAllBytes(path,_arrayFile);
				DocumentSaves.Create(NewDocument(),ImageFile.Of(path));
				CollectionAssert.AreEqual(_arrayFile,_kit.Api.ListFiles.Single().file);
				_kit.TakeRequests();
				File.WriteAllBytes(path,new byte[101]);
				ApiException ex=Assert.ThrowsExactly<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(path)));
				Assert.AreEqual("file_too_large",ex.Code);
				_kit.AssertRequests();
			}
			finally {
				File.Delete(path);
			}
		}

		///<summary>Bug 103: who may keep the letter, the sheet or the chart of a window need not have the Imaging module, which the question for the largest file asks for. The file is sent then,
		///and the question isn't asked again.</summary>
		[TestMethod]
		[DataRow(B.DocumentOrigin.Sheet,0L,DisplayName="a referral letter, the copy of a sheet")]
		[DataRow(B.DocumentOrigin.TreatPlan,0L,DisplayName="the archive of a treatment plan")]
		[DataRow(B.DocumentOrigin.PerioChart,0L,DisplayName="a perio chart")]
		[DataRow(B.DocumentOrigin.TaskAttachment,7L,DisplayName="a task's attachment")]
		public void WithoutTheImagingModule_TheFileIsSentAllTheSame(B.DocumentOrigin documentOrigin,long taskNum) {
			_kit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(403,"not_granted","Not permitted.");
			Assert.AreEqual(81L,DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:documentOrigin,taskNum:taskNum).DocNum);
			Assert.AreEqual(documentOrigin.ToString(),(string)_kit.Api.ListFiles.Single().body["Origin"]!);
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents");
			DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:documentOrigin,taskNum:taskNum);
			_kit.AssertRequests("POST /documents/Files","POST /documents");
		}

		///<summary>What the server finds too large is refused in the words of a file that isn't sent, with the most when the server says it.</summary>
		[TestMethod]
		[DataRow(422,"file_too_large","At most 47 MiB are taken while the practice keeps its images in the database."," The most, in megabytes, is 47.")]
		[DataRow(422,"file_too_large","At most 1024 MiB are taken."," The most, in megabytes, is 1024.")]
		[DataRow(422,"file_too_large","Something else.","")]
		[DataRow(413,"too_large","","")]
		public void AFileThatTheServerFindsTooLarge_IsRefusedInTheSameWords(int status,string code,string detail,string most) {
			_kit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(403,"not_granted","Not permitted.");
			_kit.Api.Serve(ApiOperations.UploadDocumentFile,call => throw new FakeSetupListsApi.Refusal(status,code,"The request body is too large",x => x["detail"]=detail));
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:B.DocumentOrigin.Sheet));
			Assert.AreEqual("file_too_large: The file is too large to be saved."+most,ex.Code+": "+ex.Message);
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files");
		}

		///<summary>Only the missing right lets the file go without the answer. Any other failure of the question stops the save, and the next save asks again.</summary>
		[TestMethod]
		public void ALargestFileThatCannotBeRead_ForAnotherReason_StopsTheSave() {
			_kit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(409,"not_in_folders","The images are not in folders");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:B.DocumentOrigin.Sheet));
			Assert.AreEqual("not_in_folders: The images are not in folders",ex.Code+": "+ex.Message);
			_kit.AssertRequests("GET /documents/Store");
			DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:B.DocumentOrigin.Sheet);
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents");
		}

		///<summary>Imported into a slot: the slot's teeth are the API's to give, and the image is turned as the phone noted it: the slot's rotation is for images that a device takes.
		///</summary>
		[TestMethod]
		public void AnImageImportedIntoASlot_KeepsItsOwnRotation() {
			B.Document document=NewDocument();
			document.MountItemNum=61;
			document.DegreesRotated=90;
			DocumentSaves.Create(document,ImageFile.Of(_arrayFile));
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("61 90",body["MountItemNum"]+" "+body["DegreesRotated"]);
			Assert.IsFalse(body.ContainsKey("ToothNumbers") || body.ContainsKey("FillDocNum"),body.ToJsonString());
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents");
		}

		///<summary>An archived plan names itself by its number, in one save.</summary>
		[TestMethod]
		public void AnArchive_HasItsNumberInItsDescription_InOneSave() {
			_kit.Api.Serve(ApiOperations.CreateDocument,call => {
				Assert.IsTrue((bool)call.Body["FillDocNum"]!);
				JsonObject stored=FormsKit.ToJson(new B.Document { DocNum=81 });
				FormsKit.Take(stored,call.Body);
				stored["Description"]=((string)stored["Description"]!).Replace("{DocNum}","81");
				return stored;
			});
			B.Document document=NewDocument();
			document.Description="TPArchive"+DocumentSaves.DocNumPlace;
			Assert.AreEqual("TPArchive81",DocumentSaves.Create(document,ImageFile.Of(_arrayFile),isDocNumFilled:true).Description);
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents");
		}

		[TestMethod]
		public void AnyEndingAFileCanHave_IsSent_OthersAreRefusedBefore() {
			foreach((string extension,bool isSent) in new[] { (".pdf",true),(".tar-gz",true),(".x y",true),("",true),("."+new string('a',20),true),("."+new string('a',21),false),(".a/b",false),
				(".a.b",false),(".a ",false),(".a?",false),("pdf",false),(".",false) })
			{
				_kit.TakeRequests();
				B.Document document=NewDocument();
				document.FileName=extension;
				if(isSent) {
					DocumentSaves.Create(document,ImageFile.Of(Encoding.UTF8.GetBytes("A file "+extension)));
				}
				else {
					Assert.AreEqual("extension",Assert.Throws<ApiException>(() => DocumentSaves.Create(document,ImageFile.Of(_arrayFile))).Code,extension);
				}
				Assert.AreEqual(isSent,_kit.TakeRequests().Contains("POST /documents/Files"),extension);
			}
		}

		[TestMethod]
		public void ALostAnswer_AndTheSameFileAgain_IsTheSameFile_AnotherIsAnother() {
			_kit.Api.CountAnswersToLose=5;
			Assert.ThrowsExactly<ApiUnavailableException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile)));
			_kit.Api.CountAnswersToLose=0;
			DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile));
			DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile));
			List<string> listKeys=_kit.Api.ListFiles.Select(x => (string)x.body["FileKey"]!).ToList();
			Assert.AreEqual(1,listKeys.SkipLast(1).Distinct().Count(),"the one that got no answer, and the same again");
			Assert.AreNotEqual(listKeys[0],listKeys.Last(),"stored since: imported once more on purpose");
		}

		[TestMethod]
		public void ARefusedRecord_TakesItsFileBack() {
			_kit.Api.Serve(ApiOperations.CreateDocument,call => throw new FakeSetupListsApi.Refusal(422,"category_invalid","No such category"));
			ApiException ex=Assert.Throws<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile)));
			Assert.AreEqual("category_invalid",ex.Code);
			Assert.AreEqual((string?)_kit.Api.ListFiles.Single().body["FileKey"],(string?)_kit.GetBody()["FileKey"]);
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents","POST /documents/Files/Discard");
		}

		private JsonObject GetRecord() {
			return JsonNode.Parse(_kit.Server.GetRequests().Single(x => x.PathAndQuery.EndsWith("/documents")).Body)!.AsObject();
		}

		///<summary>Which work the document is part of goes with the file and with the record; everything else says nothing.</summary>
		[TestMethod]
		public void WhereADocumentComesFrom_GoesWithTheFileAndTheRecord() {
			foreach((B.DocumentOrigin documentOrigin,long taskNum,string expected) in new[] { (B.DocumentOrigin.None,0L,"|"),(B.DocumentOrigin.Sheet,0L,"Sheet|"),
				(B.DocumentOrigin.TaskAttachment,0L,"TaskAttachment|"),(B.DocumentOrigin.TaskAttachment,55L,"TaskAttachment|55"),(B.DocumentOrigin.EForm,55L,"EForm|") })
			{
				_kit.TakeRequests();
				DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:documentOrigin,taskNum:taskNum);
				JsonObject record=GetRecord();
				Assert.AreEqual(expected,record["Origin"]+"|"+record["TaskNum"]);
				JsonObject file=_kit.Api.ListFiles.Last().body;
				Assert.AreEqual(expected,file["Origin"]+"|"+file["TaskNum"]);
			}
		}

		///<summary>The API decides by the origin, so its operations for a new document name no permission: what the API says it needed is shown, and one that doesn't say it yet gets the permission that the
		///program asked for.</summary>
		[TestMethod]
		public void ARefusalForAPermission_NamesTheOneThatWasAsked() {
			_kit.Api.Serve(ApiOperations.CreateDocument,call => throw new FakeSetupListsApi.Refusal(403,"not_granted","Needs Sheet Edit"));
			ApiException ex=Assert.Throws<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile)));
			Assert.AreEqual("403 not_granted Not authorized for "+B.GroupPermissions.GetDesc(B.EnumPermType.ImageCreate)+".",ex.Status+" "+ex.Code+" "+ex.Message);
			Assert.IsTrue(_kit.TakeRequests().Contains("POST /documents/Files/Discard"));
			ex=Assert.Throws<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:B.DocumentOrigin.Sheet));
			StringAssert.StartsWith(ex.Message,"Needs Sheet Edit");//with the API's detail
			_kit.Api.Serve(ApiOperations.CreateDocument,call => throw new FakeSetupListsApi.Refusal(403,"not_granted","Not granted",x => x["Permissions"]=new JsonArray("SheetEdit")));
			foreach(B.DocumentOrigin documentOrigin in new[] { B.DocumentOrigin.None,B.DocumentOrigin.Sheet }) {
				ex=Assert.Throws<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile),documentOrigin:documentOrigin));
				Assert.AreEqual("Not authorized for "+B.GroupPermissions.GetDesc(B.EnumPermType.SheetEdit)+".",ex.Message,documentOrigin.ToString());
			}
			B.Document documentOld=Stored();
			B.Document document=documentOld.Copy();
			document.Description="Mine";
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_granted","Not granted",x => x["Permissions"]=new JsonArray("ImageEdit"));
			ex=Assert.Throws<ApiException>(() => DocumentSaves.Change(document,documentOld,DocumentGesture.ItemInfo));
			Assert.AreEqual("Not authorized for "+B.GroupPermissions.GetDesc(B.EnumPermType.ImageEdit)+".",ex.Message);
		}

		///<summary>A new window that keeps a document says where it comes from, or asks Image Create as the ones named here do.</summary>
		[TestMethod]
		public void EveryWindowThatKeepsADocument_SaysWhereItComesFrom_OrAsksImageCreate() {
			string root=FrontDeskTests.FindRoot();
			string[] arrayAsking={ "DocumentWindows.cs","ChartLetterL.cs","ControlImages.cs","ControlImages.Routed.cs","ControlImages.Reads.cs","ControlImages.AcquireStart.cs","ControlImages.ImportFolder.cs","CrmTextPictureSave.cs","ControlImageDisplay.cs","ControlVideoPlayer.cs" };
			string[] arrayStatements={ "FormStatementOptions.cs","ControlAccount.cs" };//createStatementDocument's; this code is behind it
			List<string> listSilent=new List<string>();
			int countNamed=0;
			foreach(string path in new[] { "OpenPmsDental","WpfControlsOD" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar)))
			{
				string text=File.ReadAllText(path);
				foreach(Match match in Regex.Matches(text,@"(ImageStore\.Import(Archive)?|DocumentSaves\.Create)\(")) {
					int idxEnd=match.Index+match.Length;
					for(int depth=1;depth>0;idxEnd++) {
						depth+=text[idxEnd]=='(' ? 1 : text[idxEnd]==')' ? -1 : 0;
					}
					string call=text.Substring(match.Index,idxEnd-match.Index);
					if(call.Contains("documentOrigin:DocumentOrigin.")) {
						countNamed++;
					}
					else if(!arrayAsking.Concat(arrayStatements).Contains(Path.GetFileName(path))) {
						listSilent.Add(Path.GetFileName(path)+": "+call.Split('\n')[0].Trim());
					}
				}
			}
			Assert.AreEqual("",string.Join(" | ",listSilent));
			Assert.IsTrue(countNamed>=20,countNamed.ToString());
		}
		#endregion New

		#region The store cannot be reached
		private static FakeSetupListsApi.Refusal StoreUnavailable() {
			return new FakeSetupListsApi.Refusal(503,"store_unavailable","Service unavailable");
		}

		///<summary>503 is "try again later", never "not there": a delete whose read gets it deletes nothing and says so.</summary>
		[TestMethod]
		public void AStoreOutOfReach_OnARead_IsNotTakenForAnImageThatIsGone() {
			B.Document document=Stored();
			_kit.Api.Serve(ApiOperations.DeleteDocument,call => throw new AssertFailedException("nothing is deleted"));
			_kit.Api.RefusalNextRead=StoreUnavailable();
			ApiException ex=Assert.Throws<ApiException>(() => B.ImageStore.DeleteDocuments(new List<B.Document> { document },""));
			Assert.AreEqual(503,ex.Status);
			StringAssert.StartsWith(ex.Message,"The image store cannot be reached right now");
			Assert.IsTrue(_kit.Api.Documents.ContainsKey("/documents/81"));
		}

		///<summary>The file goes out again under the same key, so that it is there once whatever became of the first try.</summary>
		[TestMethod]
		public void AStoreOutOfReach_OnASave_KeepsTheFilesKey_AndTriesAgainWithIt() {
			_kit.Api.Serve(ApiOperations.DiscardDocumentFile,call => throw new AssertFailedException("the file is not taken back: the save may come"));
			_kit.Api.RefusalNext=StoreUnavailable();
			ApiException ex=Assert.Throws<ApiException>(() => DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile)));
			StringAssert.StartsWith(ex.Message,"The image store cannot be reached right now");
			Assert.AreEqual(81,DocumentSaves.Create(NewDocument(),ImageFile.Of(_arrayFile)).DocNum);
			Assert.AreEqual(1,_kit.Api.ListFiles.Select(x => (string)x.body["FileKey"]!).Distinct().Count());
		}
		#endregion The store cannot be reached

		#region Changes
		[TestMethod]
		public void AGesture_SendsItsReasonAndItsColumns_AndNothingForNothing() {
			B.Document documentOld=Stored();
			B.Document document=documentOld.Copy();
			Assert.IsFalse(DocumentSaves.Change(document,documentOld,DocumentGesture.Flip));
			_kit.AssertRequests();
			document.IsFlipped=true;
			Assert.IsTrue(DocumentSaves.Change(document,documentOld,DocumentGesture.Flip));
			FormsKit.AssertJson("{'IsFlipped':true,'Reason':'Flip'}",_kit.GetBody());
			_kit.AssertRequests("GET /documents/81","PUT /documents/81");
			document.Description="Another";
			Assert.ThrowsExactly<InvalidOperationException>(() => DocumentSaves.Change(document,documentOld,DocumentGesture.Flip));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void WhatSomebodyElseChanged_IsRefusedWhenItIsTheSame_AndKeptWhenItIsNot() {
			B.Document documentOld=Stored(x => x.Description="Theirs");
			documentOld=documentOld.Copy();
			documentOld.Description="Face";//as this window read it before
			B.Document document=documentOld.Copy();
			document.Description="Mine";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => DocumentSaves.Change(document,documentOld,DocumentGesture.ItemInfo));
			_kit.AssertRequests("GET /documents/81");
			document.Description="Face";
			document.ToothNumbers="8";
			Assert.IsTrue(DocumentSaves.Change(document,documentOld,DocumentGesture.ItemInfo));
			Assert.AreEqual("Theirs 8",_kit.Api.Documents["/documents/81"]["Description"]+" "+_kit.Api.Documents["/documents/81"]["ToothNumbers"]);
		}

		///<summary>An analysis service's findings move with the image; the API asks for a size that it cannot read itself.</summary>
		[TestMethod]
		public void ASizeTheApiDoesNotKnow_IsGivenOnce_AndTheGestureSentAgain() {
			B.Document documentOld=Stored(x => x.MountItemNum=7);
			_kit.Api.Serve(ApiOperations.PrepareDocumentImage,call => _kit.Api.Documents["/documents/81"].DeepClone());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"image_size_required","The size is not known");
			B.Document document=documentOld.Copy();
			document.IsFlipped=true;
			Assert.IsTrue(DocumentSaves.Change(document,documentOld,DocumentGesture.Flip,funcGetSize:() => new Size(600,800)));
			_kit.AssertRequests("GET /documents/81","PUT /documents/81","POST /documents/81/Prepare","PUT /documents/81");
		}

		private B.Document StoredTurnedAndCropped() {
			B.Document document=Stored(x => {
				x.MountItemNum=7;
				x.CropX=10;
				x.CropW=100;
				x.CropH=100;
				x.DegreesRotated=90;
				x.IsFlipped=true;
			});
			_kit.Api.Serve(ApiOperations.PrepareDocumentImage,call => _kit.Api.Documents["/documents/81"].DeepClone());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"image_size_required","The size is not known");
			return document;
		}

		private void AssertSavedWithTheSize(bool isDialogOK) {
			Assert.IsTrue(isDialogOK);
			Assert.AreEqual("",string.Join("|",_kit.ListShown));
			JsonNode size=JsonNode.Parse(_kit.Server.GetRequests().Single(x => x.PathAndQuery.EndsWith("/Prepare")).Body)!["Size"]!;
			Assert.AreEqual("600 800",size["PixelWidth"]+" "+size["PixelHeight"]);
			_kit.AssertRequests("GET /documents/81","PUT /documents/81","POST /documents/81/Prepare","PUT /documents/81");
		}

		[TestMethod]
		[DataRow("butCropReset_Click")]
		[DataRow("butResetAll_Click")]
		[DataRow("butSave_Click")]
		public void SizeWindow_GivesASizeTheApiDoesNotKnow(string button) {
			B.Document document=StoredTurnedAndCropped();
			BPROCTests.WindowRig.Run(() => {
				OpenPmsDental.FrmDocumentSize frmDocumentSize=new OpenPmsDental.FrmDocumentSize { DocumentCur=document,SizeRaw=new Size(600,800) };
				BPROCTests.WindowRig.Call(frmDocumentSize,"FrmDocumentSize_Load");
				BPROCTests.WindowRig.Get<WpfControls.UI.CheckBox>(frmDocumentSize,"checkIsFlipped").Checked=false;
				BPROCTests.WindowRig.Call(frmDocumentSize,button);
				AssertSavedWithTheSize(frmDocumentSize.IsDialogOK);
			});
		}

		[TestMethod]
		[DataRow("but100_Click")]
		[DataRow("butFit_Click")]
		[DataRow("butExpandFill_Click")]
		[DataRow("butSave_Click")]
		public void SizeWindowOfAMount_GivesASizeTheApiDoesNotKnow(string button) {
			B.Document document=StoredTurnedAndCropped();
			BPROCTests.WindowRig.Run(() => {
				OpenPmsDental.FrmDocumentSizeMount frmDocumentSizeMount=new OpenPmsDental.FrmDocumentSizeMount { DocumentCur=document,SizeRaw=new Size(600,800),SizeMount=new Size(300,200) };
				BPROCTests.WindowRig.Call(frmDocumentSizeMount,"FrmDocumentSizeMount_Load");
				BPROCTests.WindowRig.Get<WpfControls.UI.CheckBox>(frmDocumentSizeMount,"checkIsFlipped").Checked=false;
				BPROCTests.WindowRig.Call(frmDocumentSizeMount,button);
				AssertSavedWithTheSize(frmDocumentSizeMount.IsDialogOK);
			});
		}
		#endregion Changes

		#region Signature, note
		[TestMethod]
		public void Signing_SendsTheNoteAndTheStrokes_AndShowsWhatWasStored() {
			B.Document documentOld=Stored();
			_kit.Api.Serve(ApiOperations.SignDocument,call => {
				JsonObject stored=_kit.Api.Documents["/documents/81"];
				stored["Note"]=call.Body["Note"]!.DeepClone();
				stored["Signature"]="SEALED";
				return stored.DeepClone();
			},call => "/documents/81");
			B.Document document=documentOld.Copy();
			Assert.IsFalse(DocumentSaves.Sign(document,documentOld,null));
			document.Note="Seen";
			JsonObject signature=DocumentSaves.ToSent(false,false,x => "",new List<List<PointF>> { new List<PointF> { new PointF(1,2),new PointF(3,4) } },new SizeF(362,79),"");
			Assert.IsTrue(DocumentSaves.Sign(document,documentOld,signature));
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Seen",(string?)body["Note"]);
			Assert.AreEqual(2,body["Strokes"]![0]!.AsArray().Count);
			Assert.AreEqual("SEALED",document.Signature);
			_kit.AssertRequests("GET /documents/81","POST /documents/81/Sign");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => DocumentSaves.Sign(document.Copy(),documentOld,signature),"somebody signed it since");
		}

		///<summary>The window signs the document that the Imaging module shows. Refused, the module's has nothing that is not stored, also after Cancel; the window keeps what was typed, and Save again stores it.</summary>
		[TestMethod]
		public void ANoteThatIsRefused_StaysInItsWindow_AndIsNotShownAsStored() {
			B.Document document=Stored(x => x.Note="Before");
			bool isRefused=true;
			_kit.Api.Serve(ApiOperations.SignDocument,call => {
				if(isRefused) {
					throw new FakeSetupListsApi.Refusal(403,"not_granted","Not now.");
				}
				JsonObject stored=_kit.Api.Documents["/documents/81"];
				stored["Note"]=call.Body["Note"]!.DeepClone();
				return stored.DeepClone();
			},call => "/documents/81");
			BPROCTests.WindowRig.Run(() => {
				OpenPmsDental.FrmDocSign frmDocSign=new OpenPmsDental.FrmDocSign(document,new B.Patient { PatNum=11,LName="Exampleton",FName="Pat" });
				BPROCTests.WindowRig.Set(frmDocSign,"_isStartingUp",true);//as while it loads: the text is no change of a signature
				WpfControls.UI.TextBox textNote=BPROCTests.WindowRig.Get<WpfControls.UI.TextBox>(frmDocSign,"textNote");
				textNote.Text="Typed";
				BPROCTests.WindowRig.Call(frmDocSign,"butSave_Click");
				Assert.IsFalse(frmDocSign.IsDialogOK);
				Assert.AreEqual("Typed",textNote.Text);
				Assert.AreEqual("Before",document.Note,"What the module shows after Cancel.");
				isRefused=false;
				BPROCTests.WindowRig.Call(frmDocSign,"butSave_Click");
				Assert.IsTrue(frmDocSign.IsDialogOK);
				Assert.AreEqual("Typed",document.Note);
			});
		}

		///<summary>A pad encrypts over the 16 characters the program makes of the file and the note; they are sent as they are, in base 64.</summary>
		[TestMethod]
		public void APadsSignature_IsSentWithItsKey() {
			JsonObject sent=DocumentSaves.ToSent(false,true,x => "AB12",null,SizeF.Empty,"0123456789abcde?");
			FormsKit.AssertJson("{'Device':{'Signature':'AB12','KeyText':'"+Convert.ToBase64String(Encoding.ASCII.GetBytes("0123456789abcde?"))+"'}}",sent);
		}

		private const string _textGone="This image was deleted on another computer.";

		///<summary>The API has the file already, in the note: nothing is sent with it, and that is an empty request, not none.</summary>
		[TestMethod]
		public void AFileInTheNote_IsMadeByTheApi_AndOneWithAnAddressIsSent() {
			B.Document document=Stored(x => x.Note="_rawBase64_:.pdf_QQ==");
			_kit.Api.Serve(ApiOperations.ConvertDocumentNote,call => {
				JsonObject stored=_kit.Api.Documents["/documents/81"].DeepClone().AsObject();
				stored["Note"]="";
				stored["FileName"]=call.Body["FileName"]?.DeepClone()??"Made_81.pdf";
				return stored;
			});
			B.Document documentConverted=DocumentSaves.ConvertNote(document,null,"");
			Assert.AreEqual("81 Made_81.pdf ",documentConverted.DocNum+" "+documentConverted.FileName+" "+documentConverted.Note);
			Assert.AreEqual("{}",_kit.Server.GetRequests().Single().Body);
			_kit.AssertRequests("POST /documents/81/ConvertNote");
			documentConverted=DocumentSaves.ConvertNote(document,ImageFile.Of(_arrayFile),".pdf");
			Assert.AreEqual("File_1.pdf",documentConverted.FileName);
			Assert.AreEqual("NoteFile",(string?)_kit.Api.ListFiles.Single().body["Origin"]);
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents/81/ConvertNote");
		}
		#endregion Signature, note

		#region Deleted on another computer
		[TestMethod]
		public void AnImageThatIsGone_IsSaidInTheProgramsWords() {
			B.Document documentOld=Stored();
			_kit.Api.Documents.Remove("/documents/81");
			_kit.Api.Serve(ApiOperations.ConvertDocumentNote,call => throw new FakeSetupListsApi.Refusal(404,"not_found","Not found"));
			B.Document document=documentOld.Copy();
			document.Description="Mine";
			document.Note="Seen";
			foreach(Action action in new Action[] { () => DocumentSaves.Change(Described(documentOld),documentOld,DocumentGesture.ItemInfo),() => DocumentSaves.Sign(document,documentOld,null),
				() => DocumentSaves.ConvertNote(document,null,"") })
			{
				ApiDeletedElsewhereException ex=Assert.ThrowsExactly<ApiDeletedElsewhereException>(action);
				Assert.AreEqual("404 "+_textGone,ex.Status+" "+ex.Message);
			}
			//Deleted between the read and the save.
			Stored();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(404,"not_found","Not found");
			Assert.ThrowsExactly<ApiDeletedElsewhereException>(() => DocumentSaves.Change(Described(documentOld),documentOld,DocumentGesture.ItemInfo));
		}

		private static B.Document Described(B.Document documentOld) {
			B.Document document=documentOld.Copy();
			document.Description="Mine";
			return document;
		}

		///<summary>The window closes, so its caller fills the list again, and the image it was opened with is as it was.</summary>
		[TestMethod]
		public void AWindowOfAnImageThatIsGone_SaysSo_AndCloses() {
			B.Document document=StoredTurnedAndCropped();
			_kit.Api.RefusalNext=null;
			_kit.Api.Documents.Remove("/documents/81");
			BPROCTests.WindowRig.Run(() => {
				OpenPmsDental.FrmDocumentSize frmDocumentSize=new OpenPmsDental.FrmDocumentSize { DocumentCur=document,SizeRaw=new Size(600,800) };
				BPROCTests.WindowRig.Call(frmDocumentSize,"FrmDocumentSize_Load");
				BPROCTests.WindowRig.Get<WpfControls.UI.CheckBox>(frmDocumentSize,"checkIsFlipped").Checked=false;
				BPROCTests.WindowRig.Call(frmDocumentSize,"butSave_Click");
				Assert.IsTrue(frmDocumentSize.IsDialogOK);
			});
			Assert.AreEqual(_textGone,string.Join("|",_kit.ListShown));
			Assert.IsTrue(document.IsFlipped);
			_kit.AssertRequests("GET /documents/81");
		}

		///<summary>A gesture in the module: said, put back, and the list is filled again; refused for another reason, the list stays.</summary>
		[TestMethod]
		public void AGestureOnAnImageThatIsGone_FillsTheListAgain() {
			B.Document documentOld=Stored();
			BPROCTests.WindowRig.Run(() => {
				using OpenPmsDental.ControlImageDisplay controlImageDisplay=new OpenPmsDental.ControlImageDisplay();
				int countFilled=0;
				controlImageDisplay.EventFillTree+=(sender,isSelectionKept) => {
					Assert.IsTrue(isSelectionKept);
					countFilled++;
				};
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_granted","Not granted");
				Assert.IsFalse(Flip(controlImageDisplay,documentOld));
				Assert.AreEqual(0,countFilled);
				_kit.Api.Documents.Remove("/documents/81");
				_kit.ListShown.Clear();
				Assert.IsFalse(Flip(controlImageDisplay,documentOld));
				Assert.AreEqual(1,countFilled);
				Assert.AreEqual(_textGone,string.Join("|",_kit.ListShown));
			});
		}

		private static bool Flip(OpenPmsDental.ControlImageDisplay controlImageDisplay,B.Document documentOld) {
			B.Document document=documentOld.Copy();
			document.IsFlipped=true;
			bool isSaved=(bool)typeof(OpenPmsDental.ControlImageDisplay).GetMethod("SaveGesture",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
				.Invoke(controlImageDisplay,new object[] { document,documentOld,DocumentGesture.Flip,-1,"flipped horizontally",-1 })!;
			Assert.IsFalse(document.IsFlipped);
			return isSaved;
		}
		#endregion Deleted on another computer

		///<summary>The API says that a sheet shows the image, not which: the program names the sheets by their dates, as always, and reads them only then.</summary>
		[TestMethod]
		public void AnImageOnASheet_IsRefusedWithTheDatesOfTheSheets() {
			B.Document document=Stored();
			List<DateTime> listDates=new List<DateTime> { new DateTime(2026,1,5),new DateTime(2026,2,6) };
			int countAsked=0;
			Func<B.Document,List<DateTime>> funcGetSheetDates=x => {
				Assert.AreEqual(81,x.DocNum);
				countAsked++;
				return listDates;
			};
			void Refuse(string code) {
				_kit.Api.Serve(ApiOperations.DeleteDocument,call => throw new FakeSetupListsApi.Refusal(409,code,"A sheet shows this document"),call => "/documents/81");
			}
			Refuse("on_a_sheet");
			ApiException ex=Assert.Throws<ApiException>(() => DocumentSaves.Delete(new[] { document },funcGetSheetDates:funcGetSheetDates));
			Assert.AreEqual("Cannot delete image, it is referenced by sheets with the following dates:\r\n"+listDates[0].ToShortDateString()+"\r\n"+listDates[1].ToShortDateString(),ex.Message);
			Assert.AreEqual("409 on_a_sheet 1",ex.Status+" "+ex.Code+" "+countAsked);
			listDates.Clear();//deleted since: the API's own words
			ex=Assert.Throws<ApiException>(() => DocumentSaves.Delete(new[] { document },funcGetSheetDates:funcGetSheetDates));
			StringAssert.StartsWith(ex.Message,"A sheet shows this document");
			Refuse("on_a_task");
			Assert.Throws<ApiException>(() => DocumentSaves.Delete(new[] { document },funcGetSheetDates:funcGetSheetDates));
			Assert.AreEqual(2,countAsked);
		}

		///<summary>READS-BILLING: the dates come from listSheets: of the image, else of the other one of its pair. When they cannot be read, the API's own words stay.</summary>
		[TestMethod]
		public void TheDatesOfTheSheets_ComeFromTheApi() {
			JsonObject MakeSheet(long sheetNum,DateTime date,long patNum=11,bool isDeleted=false) {
				return ApiRowValues.ToJson(ApiRowTables.Get<B.Sheet>(),new B.Sheet { SheetNum=sheetNum,PatNum=patNum,DateTimeSheet=date,FontName="Arial",InternalNote="",Description="Letter",IsDeleted=isDeleted });
			}
			Dictionary<string,JsonObject[]> dictSheets=new Dictionary<string,JsonObject[]>();
			_kit.Api.Serve(ApiRowTables.Get<B.Sheet>().List!,call => {
				string filter=string.Join("&",call.Query.Where(x => x.Key.StartsWith("Image",StringComparison.Ordinal)).Select(x => x.Key+"="+x.Value));
				return new JsonObject { ["Items"]=new JsonArray(dictSheets.GetValueOrDefault(filter,Array.Empty<JsonObject>()).Select(x => (JsonNode)x.DeepClone()).ToArray()),["Next"]=null,["ServerDateTime"]="2026-03-04T10:15:00-08:00" };
			});
			_kit.Api.Serve(ApiOperations.ListDocumentPairs,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["DocumentPairNum"]=1,["DocNumOriginal"]=82,["DocNumDisplay"]=81 }),["Next"]=null,["ServerDateTime"]="2026-03-04T10:15:00-08:00" });
			B.Document document=Stored();
			_kit.Api.Serve(ApiOperations.DeleteDocument,call => throw new FakeSetupListsApi.Refusal(409,"on_a_sheet","A sheet shows this document"),call => "/documents/81");
			string Delete() => Assert.Throws<ApiException>(() => DocumentSaves.Delete(new[] { document })).Message;
			DateTime date=new DateTime(2026,1,5);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				dictSheets["ImageDocNum=81"]=new[] { MakeSheet(1,date),MakeSheet(2,date.AddDays(1),isDeleted:true) };
				dictSheets["ImageDocNum=82"]=new[] { MakeSheet(3,date.AddDays(2)),MakeSheet(4,date.AddDays(3),patNum:12) };
				Assert.AreEqual("Cannot delete image, it is referenced by sheets with the following dates:\r\n"+date.ToShortDateString(),Delete());
				dictSheets.Remove("ImageDocNum=81");
				Assert.AreEqual("Cannot delete image, it is referenced by sheets with the following dates:\r\n"+date.AddDays(2).ToShortDateString(),Delete());
				dictSheets.Clear();
				StringAssert.StartsWith(Delete(),"A sheet shows this document");
				_kit.Api.Serve(ApiRowTables.Get<B.Sheet>().List!,call => throw new FakeSetupListsApi.Refusal(403,"forbidden",""));
				StringAssert.StartsWith(Delete(),"A sheet shows this document","without a right for sheets");
				Assert.AreEqual(0,SheetRows.GetDatesOfMount(5).Count);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void Delete_SaysWhenItIsACancelledImport_AndOneThatIsGoneIsNoError() {
			B.Document document=Stored();
			_kit.Api.Serve(ApiOperations.DeleteDocument,call => {
				_kit.Api.Documents.Remove("/documents/81");
				return null;
			},call => "/documents/81");
			B.ImageStore.DeleteDocuments(new List<B.Document> { document },"");
			B.ImageStore.DeleteDocuments(new List<B.Document> { document },"");
			_kit.AssertRequests("GET /documents/81","DELETE /documents/81","GET /documents/81");
			Stored();
			B.ImageStore.DeleteDocuments(new List<B.Document> { document },"",isCancelled:true);
			_kit.AssertRequests("GET /documents/81","DELETE /documents/81?Reason=Cancelled");
		}

		///<summary>Every public writer of the images' tables is routed or stops: a method of these classes that runs a write without asking first is a new way past the API.</summary>
		[TestMethod]
		public void EveryWriterOfTheImagesTables_AsksWhetherTheAreaIsRouted() {
			string folder=Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDentalBusiness","Data Interface");
			int countWriters=0;
			List<string> listNotAsking=new List<string>();
			foreach(string name in new[] { "Documents","DocumentAdjusts","DocumentPairs","Mounts","MountItems","MountItemGuides","ImageDraws","PearlRequests" }) {
				string text=Regex.Replace(File.ReadAllText(Path.Combine(folder,name+".cs")).Replace("\r\n","\n"),@"/\*.*?\*/","",RegexOptions.Singleline);
				foreach(string method in Regex.Split(text,@"\n(?=\t\t(?:public|private|internal) static )").Skip(1)) {
					if(method.TrimStart().StartsWith("private",StringComparison.Ordinal)
						|| !Regex.IsMatch(method,@"Crud\.\w+Crud\.(Insert|InsertMany|Update|Delete|DeleteMany|Sync)\(|\bNonQ\(|ExecuteNonQuery"))
					{
						continue;
					}
					countWriters++;
					if(!Regex.IsMatch(method,@"ImagesCalls\.(IsRouted|IsOn|CheckDirect)\(|GetDraft\(")) {
						listNotAsking.Add(name+": "+Regex.Match(method,@"(\w+)\(").Groups[1].Value);
					}
				}
			}
			Assert.AreEqual("",string.Join(", ",listNotAsking));
			Assert.IsTrue(countWriters>25,countWriters.ToString());
		}
	}
}
