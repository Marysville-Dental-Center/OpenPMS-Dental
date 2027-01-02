// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.2 and section 11): captures through the OpenPMS API, as they are sent: the file, then one request with the key of the capture,
// the same after a lost answer and after a restart; a pair; a repeated capture; the session's lines in the log. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class CapturesRouteTests {
		private static readonly Guid _captureKey=new Guid("0f8fad5b-d9cb-469f-a165-70867728950e");
		private static readonly DateTime _dateTime=new DateTime(2026,3,4,9,30,0);
		private readonly Dictionary<string,JsonObject> _dictFiled=new Dictionary<string,JsonObject>(StringComparer.Ordinal);
		private readonly List<string> _listDiscarded=new List<string>();
		///<summary>Captures whose image somebody deleted from the chart: the API refuses their keys for good.</summary>
		private readonly HashSet<string> _hashSetDeleted=new HashSet<string>(StringComparer.Ordinal);
		///<summary>Merged patients: whom the refusal names, 0 for nobody.</summary>
		private readonly Dictionary<long,long> _dictMergedInto=new Dictionary<long,long>();
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			_kit.Api.Documents["/documents/Store"]=new JsonObject { ["Kind"]="Folder",["AcceptsFiles"]=true,["MaxFileBytes"]=100000 };
			_kit.Api.Serve(ApiOperations.UploadDocumentFile,call => {
				string fileKey=(string)call.Body["FileKey"]!;
				return new JsonObject { ["PatNum"]=call.Body["PatNum"]!.DeepClone(),["Folder"]="S/SampleJane11",["FileName"]="File_"+fileKey.Substring(0,8)+call.Body["Extension"],
					["Path"]="S/SampleJane11/File_"+fileKey.Substring(0,8)+call.Body["Extension"],["FileKey"]=fileKey,["Size"]=20,["Sha256"]=call.Body["Sha256"]!.DeepClone() };
			});
			_kit.Api.Serve(ApiOperations.DiscardDocumentFile,call => {
				_listDiscarded.Add((string)call.Body["FileKey"]!);
				return null;
			});
			_kit.Api.Serve(ApiOperations.FileCapture,call => {
				string captureKey=(string)call.Body["CaptureKey"]!;
				if(_hashSetDeleted.Contains(captureKey)) {
					throw new FakeSetupListsApi.Refusal(409,"capture_deleted","The image of this capture was deleted.");
				}
				if(_dictFiled.TryGetValue(captureKey,out JsonObject? filed)) {
					filed=filed.DeepClone().AsObject();
					filed["IsRepeated"]=true;
					return filed;
				}
				if(_dictMergedInto.TryGetValue((long)call.Body["PatNum"]!,out long patNumKept)) {
					throw new FakeSetupListsApi.Refusal(409,"patient_merged","The patient was merged into another",x => {
						if(patNumKept!=0) {
							x["references"]=new JsonArray(new JsonObject { ["kind"]="Patient",["num"]=patNumKept,["text"]="patient #"+patNumKept,["name"]="Sampleton, Anna" });
						}
					});
				}
				JsonArray jsonArrayImages=call.Body["Images"]!.AsArray();
				filed=new JsonObject { ["CaptureKey"]=captureKey,["IsRepeated"]=false,["Document"]=MakeDocument(call.Body,jsonArrayImages.Last()!,81),["DocumentOriginal"]=null,
					["MountItem"]=null };
				if(jsonArrayImages.Count==2) {
					filed["DocumentOriginal"]=MakeDocument(call.Body,jsonArrayImages[0]!,80);
				}
				if(call.Body["MountItemNum"]!=null) {
					filed["MountItem"]=FormsKit.ToJson(new B.MountItem { MountItemNum=(long)call.Body["MountItemNum"]!,MountNum=40,ItemOrder=1,TextShowing="",ToothNumbers="3" });
				}
				_dictFiled[captureKey]=filed;
				return filed.DeepClone();
			});
		}

		private static JsonObject MakeDocument(JsonObject body,JsonNode image,long docNum) {
			return FormsKit.ToJson(new B.Document { DocNum=docNum,PatNum=(long)body["PatNum"]!,FileName="File_"+((string)image["FileKey"]!).Substring(0,8)+".png",DateCreated=_dateTime,
				DocCategory=(long)image["DocCategory"]!,ImgType=B.ImageType.Radiograph,Description=(string?)body["Description"]??"",ToothNumbers="",Note="",Signature="",ExternalGUID="",OcrResponseData="",RawBase64="",
				Thumbnail="",ChartLetterHash="" });
		}

		[TestCleanup]
		public void TestCleanup() {
			CaptureSaves.FuncIsSlotDescriptionServedOverride=null;
			_kit.Dispose();
		}

		private static CaptureToFile Capture(string content="A synthetic X-ray.",long patNum=11) {
			CaptureToFile captureToFile=new CaptureToFile { CaptureKey=_captureKey,PatNum=patNum,MountNum=40,MountItemNum=61,DateCreated=_dateTime,ProvNum=4,PrintHeading=true,
				ImagingDeviceNum=12,LogText="Taken with a synthetic sensor." };
			captureToFile.ListImages.Add(new CaptureImage { File=ImageFile.Of(Encoding.UTF8.GetBytes(content)),Extension=".png",DocCategory=5 });
			return captureToFile;
		}

		[TestMethod]
		public void ACapture_IsItsFile_ThenOneRequest() {
			CaptureFiled captureFiled=CaptureSaves.File(Capture());
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents/Captures");
			Assert.AreEqual("81 61 False",captureFiled.Document.DocNum+" "+captureFiled.MountItem!.MountItemNum+" "+captureFiled.IsRepeated);
			Assert.AreEqual(_captureKey.ToString("D")+" 11 40 61 4 12 Radiograph true",body["CaptureKey"]+" "+body["PatNum"]+" "+body["MountNum"]+" "+body["MountItemNum"]+" "
				+body["ProvNum"]+" "+body["ImagingDeviceNum"]+" "+body["ImgType"]+" "+body["PrintHeading"]);
			Assert.AreEqual((string?)_kit.Api.ListFiles.Single().body["FileKey"],(string?)body["Images"]![0]!["FileKey"]);
			Assert.IsFalse(body.ContainsKey("ToothNumbers") || body.ContainsKey("Description") || body.ContainsKey("Extra") || body.ContainsKey("Recovery"),
				"An image in a slot has the slot's.");
		}

		///<summary>"Incomplete image" of an X-ray in its slot, as it is stored: with the image, to a server that takes it there, and else with the image's own edit right after. Server 1.0.0 refuses it with the
		///image. When the edit is refused, the image is filed all the same.</summary>
		[TestMethod]
		[DataRow(true,false,"Incomplete image")]
		[DataRow(false,false,"Incomplete image")]
		[DataRow(false,true,"")]
		public void TheDescriptionOfAnImageInASlot_IsStored(bool isServed,bool isEditRefused,string stored) {
			CaptureSaves.FuncIsSlotDescriptionServedOverride=() => isServed;
			const string PATH="/documents/81";
			_kit.Api.Documents[PATH]=MakeDocument(new JsonObject { ["PatNum"]=11L },new JsonObject { ["FileKey"]="00000000",["DocCategory"]=5L },81);
			int countEdits=0;
			_kit.Api.Serve(ApiOperations.UpdateDocument,call => {
				countEdits++;
				if(isEditRefused) {
					throw new FakeSetupListsApi.Refusal(403,"permission_denied","You may not edit this image.");
				}
				Assert.AreEqual("ItemInfo",(string?)call.Body["Reason"]);
				_kit.Api.Documents[PATH]["Description"]=call.Body["Description"]!.DeepClone();
				return _kit.Api.Documents[PATH].DeepClone();
			},call => PATH);
			CaptureToFile captureToFile=Capture();
			captureToFile.Description="Incomplete image";
			CaptureFiled captureFiled=CaptureSaves.File(captureToFile);
			Assert.AreEqual(81L,captureFiled.Document.DocNum);
			Assert.AreEqual(stored,captureFiled.Document.Description);
			Assert.AreEqual(isServed ? 0 : 1,countEdits);
			Assert.AreEqual(isServed ? "Incomplete image" : "",(string?)_dictFiled[_captureKey.ToString("D")]["Document"]!["Description"]);
			Assert.AreEqual(stored,isServed ? (string?)_dictFiled[_captureKey.ToString("D")]["Document"]!["Description"] : (string?)_kit.Api.Documents[PATH]["Description"]);
		}

		///<summary>An image that is whole needs no second save.</summary>
		[TestMethod]
		public void AnImageInASlotWithoutADescription_IsOneRequest() {
			CaptureSaves.FuncIsSlotDescriptionServedOverride=() => false;
			CaptureSaves.File(Capture());
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents/Captures");
		}

		///<summary>A photo has its own teeth, also none, and its own rotation, in its slot and beside it.</summary>
		[TestMethod]
		public void APhotosOwnTeethAndRotation_GoWithIt() {
			foreach((string teeth,int degrees,bool isExtra,string expected) in new[] { ("8,9",90,false,"8,9|90"),("",0,false,"|0"),("8",270,true,"8|270"),("8",45,false,"8|") }) {
				CaptureToFile captureToFile=Capture();
				captureToFile.CaptureKey=Guid.NewGuid();
				captureToFile.ToothNumbers=teeth;
				captureToFile.DegreesRotated=degrees;
				captureToFile.IsExtra=isExtra;
				captureToFile.IsOwnTeethAndRotation=true;
				CaptureSaves.File(captureToFile);
				JsonObject body=_kit.GetBody();
				Assert.IsTrue(body.ContainsKey("ToothNumbers"));
				Assert.AreEqual(expected,body["ToothNumbers"]+"|"+body["DegreesRotated"]);
			}
		}

		///<summary>Without an answer the caller keeps the image, and sends the same again, also from a program that was started again.</summary>
		[TestMethod]
		public void AfterALostAnswer_TheSameCaptureIsFound() {
			_kit.Api.CountAnswersToLose=9;
			ApiException ex=Assert.Throws<ApiException>(() => CaptureSaves.File(Capture()));
			Assert.IsTrue(CaptureSaves.IsToWait(ex));
			_kit.Api.CountAnswersToLose=0;
			CaptureSaves.File(Capture());
			Assert.AreEqual(1,_dictFiled.Count);
			Assert.AreEqual(1,_kit.Api.ListFiles.Select(x => (string?)x.body["FileKey"]).Distinct().Count(),"The same file has the same key.");
			Assert.AreEqual(0,_listDiscarded.Count);
		}

		///<summary>Kept as a picture and written anew, the file has other bytes: the capture is the same, and the second file is taken back.</summary>
		[TestMethod]
		public void ARepeatedCapture_TakesItsNewFileBack() {
			CaptureSaves.File(Capture());
			Assert.IsTrue(CaptureSaves.File(Capture("The same X-ray, written anew.")).IsRepeated);
			Assert.AreEqual((string?)_kit.Api.ListFiles.Last().body["FileKey"],_listDiscarded.Single());
			//Reassigned to another patient although it was filed: said, and not taken for filed.
			ApiException ex=Assert.Throws<ApiException>(() => CaptureSaves.File(Capture(patNum:12)));
			Assert.AreEqual("filed_for_other_patient",ex.Code);
			Assert.IsFalse(CaptureSaves.IsToWait(ex));
		}

		[TestMethod]
		public void OnlyWhatTheServerMayYetDo_IsSentAgainByItself() {
			foreach((int status,bool isToWait) in new[] { (503,true),(502,true),(504,true),(500,false),(409,false),(422,false),(403,false) }) {
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(status,status==503 ? "store_unavailable" : "synthetic","Synthetic");
				ApiException ex=Assert.Throws<ApiException>(() => CaptureSaves.File(Capture()));
				Assert.AreEqual(isToWait,CaptureSaves.IsToWait(ex),status.ToString());
			}
		}

		[TestMethod]
		public void APair_IsTwoFilesAndOneRequest() {
			CaptureToFile captureToFile=Capture();
			captureToFile.ListImages[0].Role="Display";
			captureToFile.ListImages.Insert(0,new CaptureImage { Role="Original",File=ImageFile.Of(Encoding.UTF8.GetBytes("DICM")),Extension=".dcm",DocCategory=6,Description="16-bit original: Slot 1",
				WindowingMin=10,WindowingMax=200 });
			captureToFile.CaptureId="cap-1";
			captureToFile.Rendering="vendor8";
			CaptureFiled captureFiled=CaptureSaves.File(captureToFile);
			Assert.AreEqual("81 80",captureFiled.Document.DocNum+" "+captureFiled.DocumentOriginal!.DocNum);
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("GET /documents/Store","POST /documents/Files","POST /documents/Files","POST /documents/Captures");
			Assert.AreEqual("Original 6 10 200 16-bit original: Slot 1 Display 5",string.Join(" ",new[] { "Role","DocCategory","WindowingMin","WindowingMax","Description" }
				.Select(x => body["Images"]![0]![x]))+" "+body["Images"]![1]!["Role"]+" "+body["Images"]![1]!["DocCategory"]);
			Assert.AreEqual("cap-1 vendor8",body["CaptureId"]+" "+body["Rendering"]);
		}

		[TestMethod]
		public void AKeptImage_IsFiledWithWhoTookIt_AsAnExtra() {
			CaptureToFile captureToFile=Capture();
			captureToFile.IsExtra=true;
			captureToFile.Recovery=new CaptureRecovery { Kind="Assigned",ReceivedAt=_dateTime,TakenByUserNum=9,Text="file x.bmp" };
			CaptureSaves.File(captureToFile);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("true 61",body["Extra"]+" "+body["MountItemNum"]);
			FormsKit.AssertJson("{'Kind':'Assigned','ReceivedAt':'"+FormsKit.ToText(_dateTime)+"','Text':'file x.bmp','TakenByUserNum':9}",body["Recovery"]);
		}

		///<summary>Deleted from the chart by mistake, and filed again by a person from the copies on the computer: it is there again, once however often the same filing is sent, and
		///again after it was deleted a second time. The file that was sent with the old key is taken back.</summary>
		[TestMethod]
		public void AnImageThatWasDeleted_IsFiledAgainByAPerson_Once() {
			foreach(string kind in new[] { "Recovered","Reassigned","Assigned","" }) {
				_dictFiled.Clear();
				_listDiscarded.Clear();
				CaptureToFile captureToFile=Capture();
				captureToFile.CaptureKey=Guid.NewGuid();
				if(kind=="") {//a photo or a video of Unsaved photos
					captureToFile.IsByPerson=true;
				}
				else {
					captureToFile.Recovery=new CaptureRecovery { Kind=kind,ReceivedAt=_dateTime,TakenByUserNum=9,PatNumFrom=12,Reason="Wrong chart",Text="file x.bmp" };
				}
				_hashSetDeleted.Add(captureToFile.CaptureKey.ToString("D"));
				Assert.IsFalse(CaptureSaves.File(captureToFile).IsRepeated,kind);
				string keyAgain=_dictFiled.Keys.Single();
				Assert.AreNotEqual(captureToFile.CaptureKey.ToString("D"),keyAgain);
				List<string> listFileKeys=_kit.Api.ListFiles.TakeLast(2).Select(x => (string)x.body["FileKey"]!).ToList();
				Assert.AreEqual(listFileKeys[0],_listDiscarded.Single(),kind);
				Assert.AreNotEqual(listFileKeys[0],listFileKeys[1],kind);
				Assert.IsTrue(CaptureSaves.File(captureToFile).IsRepeated,"The same filing again: the same image.");
				Assert.AreEqual(1,_dictFiled.Count);
				_hashSetDeleted.Add(keyAgain);
				_dictFiled.Clear();
				Assert.IsFalse(CaptureSaves.File(captureToFile).IsRepeated,"deleted a second time");
				Assert.IsFalse(_hashSetDeleted.Contains(_dictFiled.Keys.Single()));
			}
		}

		///<summary>What is sent by itself, after a lost answer or when the server is back, never brings back an image that somebody deleted: it is refused, and kept for a person.
		///Its file is taken back, or the API would file it a day later.</summary>
		[TestMethod]
		public void AnImageThatWasDeleted_DoesNotComeBackByItself() {
			_hashSetDeleted.Add(_captureKey.ToString("D"));
			ApiException ex=Assert.Throws<ApiException>(() => CaptureSaves.File(Capture()));
			Assert.AreEqual("capture_deleted",ex.Code);
			Assert.IsFalse(CaptureSaves.IsToWait(ex));
			Assert.AreEqual(0,_dictFiled.Count);
			Assert.AreEqual((string?)_kit.Api.ListFiles.Single().body["FileKey"],_listDiscarded.Single());
		}

		///<summary>To another patient: Image Edit is enough in the window, so the file says what it is for; else the API would ask Image Create for it.</summary>
		[TestMethod]
		public void AReassignedImage_SaysSoWithItsFile() {
			CaptureToFile captureToFile=Capture();
			captureToFile.Recovery=new CaptureRecovery { Kind="Reassigned",ReceivedAt=_dateTime,TakenByUserNum=9,PatNumFrom=12,Reason="Wrong chart",Text="file x.bmp" };
			CaptureSaves.File(captureToFile);
			FormsKit.AssertJson("{'ReceivedAt':'"+FormsKit.ToText(_dateTime)+"'}",_kit.Api.ListFiles.Last().body["Reassign"]);
			captureToFile.CaptureKey=Guid.NewGuid();
			captureToFile.Recovery.Kind="Assigned";
			CaptureSaves.File(captureToFile);
			Assert.IsFalse(_kit.Api.ListFiles.Last().body.ContainsKey("Reassign"));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_granted","Not granted");
			ApiException ex=Assert.Throws<ApiException>(() => CaptureSaves.File(captureToFile));
			Assert.AreEqual("Not authorized for "+B.GroupPermissions.GetDesc(B.EnumPermType.ImageCreate)+".",ex.Message);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_granted","Not granted",x => x["Permissions"]=new JsonArray("ImageEdit"));
			ex=Assert.Throws<ApiException>(() => CaptureSaves.File(captureToFile));
			Assert.AreEqual("Not authorized for "+B.GroupPermissions.GetDesc(B.EnumPermType.ImageEdit)+".",ex.Message,"What the API says it needed.");
		}

		///<summary>Nobody asks first whether the patient was merged: that would need a right that who takes X-rays may not have. The refusal names whose chart was kept, over every further merge, and the image
		///goes there: with a key of its own, and its file given again, as the first one belongs to the merged patient and is taken back. Once, however often it is sent.</summary>
		[TestMethod]
		public void APatientWhoWasMerged_TheImageGoesIntoTheChartThatWasKept_Once() {
			foreach(string kind in new[] { "","Assigned","Recovered" }) {//the one who took it, by itself, and a person who files it later
				foreach(long patNumKept in new long[] { 12,13 }) {
					_dictMergedInto.Clear();
					_dictMergedInto[11]=patNumKept;
					if(patNumKept==13) {
						_dictMergedInto[12]=13;//merged twice: the first answer names the last
					}
					_dictFiled.Clear();
					_listDiscarded.Clear();
					CaptureToFile captureToFile=Capture();
					captureToFile.CaptureKey=Guid.NewGuid();
					if(kind!="") {
						captureToFile.Recovery=new CaptureRecovery { Kind=kind,ReceivedAt=_dateTime,TakenByUserNum=9,Text="file x.bmp" };
					}
					_kit.TakeRequests();
					CaptureFiled captureFiled=CaptureSaves.File(captureToFile);
					Assert.AreEqual(patNumKept+" Sampleton, Anna",captureFiled.Document.PatNum+" "+captureFiled.NameOfKept);
					Assert.IsFalse(_kit.ListLog.Any(x => x.Contains("Sampleton")),"No name in the log.");
					Assert.IsFalse(captureFiled.IsRepeated);
					Assert.AreEqual(40L,(long)_kit.GetBody()["MountNum"]!,"The merge moved the mount, and the image keeps its place.");
					CollectionAssert.AreEqual(new[] { "POST /documents/Files","POST /documents/Captures","POST /documents/Files/Discard","POST /documents/Files","POST /documents/Captures" },
						_kit.TakeRequests().Where(x => x.StartsWith("POST",StringComparison.Ordinal)).ToList());
					List<JsonObject> listFiles=_kit.Api.ListFiles.TakeLast(2).Select(x => x.body).ToList();
					Assert.AreEqual("11 "+patNumKept,listFiles[0]["PatNum"]+" "+listFiles[1]["PatNum"]);
					Assert.AreNotEqual((string?)listFiles[0]["FileKey"],(string?)listFiles[1]["FileKey"]);
					Assert.AreEqual((string?)listFiles[0]["FileKey"],_listDiscarded.Single());
					Assert.AreNotEqual(captureToFile.CaptureKey.ToString("D"),_dictFiled.Keys.Single());
					Assert.IsTrue(CaptureSaves.File(captureToFile).IsRepeated,"Its answer was lost, and it is sent again: the same image.");
					Assert.AreEqual(1,_dictFiled.Count);
				}
			}
		}

		///<summary>The kept chart is merged too before the image is there; then merges that lead in a circle, a refusal that names nobody, and a second refusal for another reason: the image waits.</summary>
		[TestMethod]
		public void APatientWhoWasMerged_ASecondRefusal() {
			_dictMergedInto[11]=12;
			_dictMergedInto[12]=13;
			Assert.AreEqual(13,CaptureSaves.File(Capture()).Document.PatNum);
			_dictFiled.Clear();
			void AssertRefused(string code,CaptureToFile captureToFile) {
				ApiException ex=Assert.Throws<ApiException>(() => CaptureSaves.File(captureToFile));
				Assert.AreEqual(code,ex.Code);
				Assert.IsFalse(CaptureSaves.IsToWait(ex));
				Assert.AreEqual(0,_dictFiled.Count);
			}
			_dictMergedInto[13]=11;
			AssertRefused("patient_merged",Capture());
			_dictMergedInto.Clear();
			_dictMergedInto[11]=0;
			AssertRefused("patient_merged",Capture());
			_dictMergedInto[11]=12;
			_hashSetDeleted.Add(CaptureSaves.MakeKey(_captureKey.ToString("D"),"merged","12").ToString("D"));
			AssertRefused("capture_deleted",Capture());
			CaptureToFile captureToFileReassigned=Capture();
			captureToFileReassigned.Recovery=new CaptureRecovery { Kind="Reassigned",ReceivedAt=_dateTime,TakenByUserNum=9,PatNumFrom=14,Reason="Wrong chart",Text="file x.bmp" };
			AssertRefused("patient_merged",captureToFileReassigned);//a person chose this patient, and chooses again
		}

		[TestMethod]
		public void WhatHappensWithoutAnImage_IsLoggedByItsKind() {
			_kit.Api.Serve(ApiOperations.LogCaptureEvent,call => null);
			_kit.Api.Serve(ApiOperations.LogCaptureDiscarded,call => null);
			CaptureSaves.LogEvent("Summary",11,"3 images");
			FormsKit.AssertJson("{'Kind':'Summary','PatNum':11,'Text':'3 images'}",_kit.GetBody());
			CaptureSaves.LogDiscarded(0,_dateTime,"file x.bmp");
			Assert.IsNull(_kit.GetBody()["PatNum"]);
			_kit.AssertRequests("POST /documents/Captures/Log","POST /documents/Captures/Discarded");
		}
	}
}
