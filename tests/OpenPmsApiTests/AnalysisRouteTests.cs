// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.7, 4.4 and section 11): what an image analysis service found, through the OpenPMS API: the status and the findings in one
// save, in the image's own pixels, also when a cropped and turned picture of the image was sent, and an answer that comes too late dropped. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Pearl;
using B=OpenPmsDentalBusiness;
using PearlBridge=OpenPmsDentalBusiness.Bridges.Pearl;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AnalysisRouteTests {
		private const string _path="/documents/81/Analysis";
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			_kit.Api.Documents[_path]=new JsonObject { ["DocNum"]=81,["Status"]="Polling",["RequestId"]="request-1",["Findings"]=new JsonArray() };
			_kit.Api.Serve(ApiOperations.SaveImageAnalysis,call => {
				JsonObject analysis=_kit.Api.Documents[_path];
				if((string?)analysis["RequestId"]!=(string?)call.Body["RequestId"]) {
					throw new FakeSetupListsApi.Refusal(409,"analysis_changed","The image was sent again since.");
				}
				FormsKit.Take(analysis,call.Body);
				return analysis.DeepClone();
			},call => _path);
			_kit.Api.Serve(ApiOperations.DeleteImageAnalysis,call => {
				_kit.Api.Documents.Remove(_path);
				return null;
			},call => _path);
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.PearlRequest Request(string requestId="request-1") {
			return new B.PearlRequest { DocNum=81,RequestId=requestId,RequestStatus=B.EnumPearlStatus.Polling };
		}

		[TestMethod]
		public void TheStatus_IsSavedForTheImage() {
			B.PearlRequests.UpdateStatusForRequests(new List<B.PearlRequest> { Request() },B.EnumPearlStatus.TimedOut);
			FormsKit.AssertJson("{'RequestId':'request-1','Status':'TimedOut'}",_kit.GetBody());
			_kit.AssertRequests("GET /documents/81/Analysis","PUT /documents/81/Analysis");
			Assert.AreEqual(B.EnumPearlStatus.TimedOut,AnalysisSaves.GetStatus(Request()));
		}

		///<summary>Of an image that was sent, the program asks the service by the request's RequestId, and names it in each save. The image's view, by which it was read, has none: every save was refused, and no
		///finding was ever stored.</summary>
		[TestMethod]
		public void ARequestReadByItsImage_HasItsRequestId() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				_kit.Api.Documents[_path]["DateTSent"]="2026-03-04T10:15:00-08:00";
				B.PearlRequest pearlRequest=B.PearlRequests.GetOneByDocNum(81);
				Assert.AreEqual((81L,"request-1",B.EnumPearlStatus.Polling),(pearlRequest.DocNum,pearlRequest.RequestId,pearlRequest.RequestStatus));
				Assert.AreEqual(2026,pearlRequest.DateTSent.Year);
				B.PearlRequests.UpdateStatusForRequests(new List<B.PearlRequest> { pearlRequest },B.EnumPearlStatus.TimedOut);
				FormsKit.AssertJson("{'RequestId':'request-1','Status':'TimedOut'}",_kit.GetBody());
				_kit.Api.Documents[_path]=new JsonObject { ["DocNum"]=81,["Status"]=null,["RequestId"]=null,["Findings"]=new JsonArray() };
				Assert.IsNull(B.PearlRequests.GetOneByDocNum(81),"never sent");
				_kit.Api.Documents.Remove(_path);
				Assert.IsNull(B.PearlRequests.GetOneByDocNum(81),"the image is gone");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>An image goes to Pearl by itself right after it was stored, for each file of an import. When its request can't be read at that moment the import goes on with the next file: the thread that
		///sends asks again, and tells the user when it gets no answer either.</summary>
		[TestMethod]
		public void ARequestThatCannotBeRead_DoesNotStopTheImport() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				using Bitmap bitmap=new Bitmap(4,4);
				B.Patient patient=new B.Patient { PatNum=5,FName="Ada",LName="Sampleton" };
				B.Document document=new B.Document { DocNum=81,PatNum=5,FileName="sample.png" };
				_kit.Api.RefusalNextRead=new FakeSetupListsApi.Refusal(403,"forbidden","Not now.");
				using(PearlBridge? pearl=PearlBridge.SetupPearlForSendingSingle(patient,document,bitmap)) {
					Assert.AreEqual(81,pearl?.Document_.DocNum);
				}
				_kit.AssertRequests("GET /documents/81/Analysis");
				Assert.IsNull(PearlBridge.SetupPearlForSendingSingle(patient,document,bitmap),"Read, and it is on its way already.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>The image was moved between the read and the save: the save is made again, since what it says is of the request and not of the place.</summary>
		[TestMethod]
		public void AnImageThatIsChangedMeanwhile_DoesNotLoseItsAnswer() {
			_kit.Api.ActionBeforeWrite=() => _kit.Api.Documents[_path]["MountNum"]=40;
			B.PearlRequest pearlRequest=Request();
			pearlRequest.RequestStatus=B.EnumPearlStatus.NoResults;
			B.PearlRequests.Update(pearlRequest);
			Assert.AreEqual("NoResults",(string?)_kit.Api.Documents[_path]["Status"]);
			_kit.AssertRequests("GET /documents/81/Analysis","PUT /documents/81/Analysis","GET /documents/81/Analysis","PUT /documents/81/Analysis");
		}

		#region The answer
		///<summary>The worker's step after the service answered. mountItem: the picture that was sent is the one of that slot.</summary>
		private static void SaveResults(B.Document document,B.MountItem? mountItem,Size sizeImage,Size sizeSent,string requestId,params Annotation[] arrayAnnotations) {
			SaveResult(document,mountItem,sizeImage,sizeSent,requestId,new Result { is_completed=true,annotations=arrayAnnotations,toothParts=Array.Empty<ToothPart>() });
		}

		private static void SaveResult(B.Document document,B.MountItem? mountItem,Size sizeImage,Size sizeSent,string requestId,Result result) {
			using Bitmap bitmap=new Bitmap(sizeSent.Width,sizeSent.Height);
			PearlBridge pearl=new PearlBridge { Document_=document,Bitmap_=bitmap,MountItem_=mountItem };
			Set(pearl,"_documentSent",document.Copy());
			Set(pearl,"_sizeImageSent",sizeImage);
			Set(pearl,"_pearlRequest",Request(requestId));
			try {
				typeof(PearlBridge).GetMethod("SaveResultsRouted",BindingFlags.NonPublic|BindingFlags.Instance)!
					.Invoke(pearl,new object[] { result });
			}
			catch(TargetInvocationException ex) {
				throw ex.InnerException!;
			}
		}

		private static void Set(PearlBridge pearl,string field,object value) {
			typeof(PearlBridge).GetField(field,BindingFlags.NonPublic|BindingFlags.Instance)!.SetValue(pearl,value);
		}

		///<summary>A line from one point of the picture that was sent to another, with its text.</summary>
		private static Annotation Line(int x1,int y1,int x2,int y2) {
			return new Annotation { category_id=EnumCategory.Measurements,stroke_color="#FFFFFFFF",line_segment=new LineSegment { x1=x1,y1=y1,x2=x2,y2=y2 },
				text=new Text { text="3.2mm",x=x1,y=y1 } };
		}

		private static float[] GetPoints(JsonNode finding) {
			return ((string)finding["DrawingSegment"]!).Split(';',',').Select(x => float.Parse(x,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
		}

		[TestMethod]
		public void TheFindings_AreSavedWithTheStatus() {
			SaveResults(new B.Document { DocNum=81 },null,new Size(200,100),new Size(200,100),"request-1",Line(10,20,30,40));
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("GET /documents/81/Analysis","PUT /documents/81/Analysis");
			Assert.AreEqual("Received request-1 Text Line",body["Status"]+" "+body["RequestId"]+" "+string.Join(" ",body["Findings"]!.AsArray().Select(x => x!["DrawType"])));
			CollectionAssert.AreEqual(new float[] { 10,20,30,40 },GetPoints(body["Findings"]![1]!));
			StringAssert.Contains((string?)body["Findings"]![0]!["DrawText"],"3.2mm");
		}

		///<summary>An image in a mount is sent as it shows there, here turned by a quarter: 100 by 200 of an image of 200 by 100. The API gets the points in the image itself.
		///</summary>
		[TestMethod]
		public void OfATurnedPicture_TheFindingsComeBackInTheImagesOwnPixels() {
			SaveResults(new B.Document { DocNum=81,MountItemNum=61,DegreesRotated=90 },new B.MountItem { MountItemNum=61,Xpos=500,Width=100,Height=200 },new Size(200,100),
				new Size(100,200),"request-1",Line(90,20,90,60));
			//Turned clockwise, (x,y) of the image is at (100-y,x): so (90,20) was (20,10), and (90,60) was (60,10).
			float[] arrayPoints=GetPoints(_kit.GetBody()["Findings"]![1]!);
			float[] arrayExpected={ 20,10,60,10 };
			for(int i=0;i<4;i++) {
				Assert.AreEqual(arrayExpected[i],arrayPoints[i],1.01f,string.Join(",",arrayPoints));
			}
		}

		///<summary>The image is in a mount and the API cannot read its size from the file: it gets the size of the picture that was sent, and the findings are saved.</summary>
		[TestMethod]
		public void AnImageWhoseSizeTheApiCannotRead_GetsItsFindings() {
			JsonObject? size=null;
			_kit.Api.Serve(ApiOperations.PrepareDocumentImage,call => {
				size=call.Body["Size"]!.DeepClone().AsObject();
				return FormsKit.ToJson(new B.Document { DocNum=81,PatNum=11,FileName="File_81.jpg",DateCreated=new DateTime(2026,3,4),DocCategory=5,Description="",ToothNumbers="",Note="",
					Signature="",ExternalGUID="",OcrResponseData="",RawBase64="",Thumbnail="",ChartLetterHash="" });
			});
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"image_size_required","The size of the image is needed.");
			SaveResults(new B.Document { DocNum=81 },null,new Size(200,100),new Size(200,100),"request-1",Line(10,20,30,40));
			_kit.AssertRequests("GET /documents/81/Analysis","PUT /documents/81/Analysis","POST /documents/81/Prepare","GET /documents/81/Analysis","PUT /documents/81/Analysis");
			FormsKit.AssertJson("{'PixelWidth':200,'PixelHeight':100}",size);
			Assert.AreEqual("Received 2",_kit.Api.Documents[_path]["Status"]+" "+_kit.Api.Documents[_path]["Findings"]!.AsArray().Count);
			//Asked for again although it was given: once, not for ever.
			_kit.Api.Serve(ApiOperations.SaveImageAnalysis,call => throw new FakeSetupListsApi.Refusal(422,"image_size_required","The size of the image is needed."),call => _path);
			Assert.Throws<ApiException>(() => SaveResults(new B.Document { DocNum=81 },null,new Size(200,100),new Size(200,100),"request-1",Line(10,20,30,40)));
		}

		[TestMethod]
		public void AnAnswerThatComesTooLate_ChangesNothing() {
			SaveResults(new B.Document { DocNum=81 },null,new Size(200,100),new Size(200,100),"request-0",Line(10,20,30,40));
			Assert.AreEqual("Polling request-1 0",_kit.Api.Documents[_path]["Status"]+" "+_kit.Api.Documents[_path]["RequestId"]+" "+_kit.Api.Documents[_path]["Findings"]!.AsArray().Count);
			_kit.Api.Documents.Remove(_path);
			SaveResults(new B.Document { DocNum=81 },null,new Size(200,100),new Size(200,100),"request-1",Line(10,20,30,40));//the image was deleted
		}

		private static Polygon[] Triangle() {
			return new[] { new Polygon { x=0.1,y=0.1 },new Polygon { x=0.5,y=0.1 },new Polygon { x=0.5,y=0.5 } };
		}

		///<summary>Bug 74: a finding whose points are missing stopped the whole answer, and one with an empty list was stored as a drawing that cannot be drawn.</summary>
		[TestMethod]
		public void AFindingWithoutPoints_IsLeftOut_AndTheOthersAreSaved() {
			Result result=new Result { is_completed=true,annotations=new[] { new Annotation { category_id=EnumCategory.Calculus,stroke_color="#FFFFFFFF",polygon=Array.Empty<Polygon>() },
				new Annotation { category_id=EnumCategory.Calculus,stroke_color="#FFFFFFFF",polygon=Triangle() } },
				toothParts=new[] { new ToothPart(),new ToothPart { polygon=Array.Empty<Polygon>() },new ToothPart { polygon=Triangle() } } };
			SaveResult(new B.Document { DocNum=81 },null,new Size(200,100),new Size(200,100),"request-1",result);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Received 2",body["Status"]+" "+body["Findings"]!.AsArray().Count);
			Assert.IsTrue(body["Findings"]!.AsArray().All(x => GetPoints(x!).Length==6));
			result.annotations=null;
			SaveResult(new B.Document { DocNum=81 },null,new Size(200,100),new Size(200,100),"request-1",result);
			Assert.AreEqual(1,_kit.GetBody()["Findings"]!.AsArray().Count,"tooth parts alone");
		}

		///<summary>Bug 74: one that is stored already leaves the image and the other drawings on the screen.</summary>
		[TestMethod]
		public void AStoredDrawingWithoutPoints_DrawsNothing() {
			using Bitmap bitmap=new Bitmap(20,20);
			using Graphics g=Graphics.FromImage(bitmap);
			B.ImageDraw imageDraw=new B.ImageDraw { DrawType=B.ImageDrawType.Polygon,ColorDraw=System.Drawing.Color.Red };
			imageDraw.SetDrawingSegment(new List<PointF> { new PointF(0,0),new PointF(20,0),new PointF(20,20),new PointF(0,20) });
			B.ImageHelper.DrawDrawings(g,0,new List<B.ImageDraw> { new B.ImageDraw { DrawType=B.ImageDrawType.Polygon,ColorDraw=System.Drawing.Color.Blue,DrawingSegment="" },imageDraw });
			Assert.AreEqual(System.Drawing.Color.Red.ToArgb(),bitmap.GetPixel(10,10).ToArgb());
		}
		#endregion The answer

		[TestMethod]
		public void DeletingTheFindings_IsOneCall_AndNothingIsWrittenDirectly() {
			AnalysisSaves.Delete(81);
			_kit.AssertRequests("GET /documents/81/Analysis","DELETE /documents/81/Analysis");
			AnalysisSaves.Delete(81);//gone already
			Assert.Throws<InvalidOperationException>(() => B.PearlRequests.DeleteByDocNum(81));
			Assert.Throws<InvalidOperationException>(() => B.ImageDraws.DeleteByDocNumAndVendor(81,B.EnumImageAnnotVendor.Pearl));
			//The findings move with their image, in the API: the program writes none of them.
			_kit.TakeRequests();
			B.MountRegroup.MoveAiDrawings(new B.Document { DocNum=81 },null,new B.Document { DocNum=81 },new B.MountItem { Width=10,Height=10 },x => new Size(1,1));
			_kit.AssertRequests();
		}
	}
}
