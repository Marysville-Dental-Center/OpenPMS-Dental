// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.3, 3.6, 4.7 and section 11): drawings and adjustments through the OpenPMS API: each drawing once and in order, also with a
// temporary number, a save without an answer held until the user decides, a refused one said, and the window and filters of an image. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class DrawingsRouteTests {
		private FormsKit _kit=null!;
		private readonly List<string> _listAsked=new List<string>();
		private readonly List<string> _listTexts=new List<string>();
		private readonly Queue<bool> _queueAnswers=new Queue<bool>();
		private long _numDraw=500;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			DrawingSaves.IsImmediate=true;
			DrawingSaves.SetAsker((ex,canTryAgain,listTexts) => {
				_listAsked.Add(ex.Code+" "+canTryAgain);
				_listTexts.AddRange(listTexts);
				return canTryAgain && _queueAnswers.Dequeue();
			},() => "Sampleton, Ann");
			_kit.Api.Serve(ApiOperations.CreateImageDraw,call => {
				long num=++_numDraw;
				JsonObject row=new JsonObject { ["ImageDrawNum"]=num,["DocNum"]=81,["MountNum"]=null,["ColorDraw"]=0,["ColorBack"]=0,["DrawingSegment"]="",["DrawText"]="",
					["FontSize"]=0,["DrawType"]="Pen" };
				FormsKit.Take(row,call.Body);
				_kit.Api.Documents["/imagedraws/"+num]=row;
				return row.DeepClone();
			});
			_kit.Api.Serve(ApiOperations.UpdateImageDraw,call => {
				JsonObject row=_kit.Api.Documents["/imagedraws/"+call.Values[0]];
				FormsKit.Take(row,call.Body);
				return row.DeepClone();
			},call => "/imagedraws/"+call.Values[0]);
			_kit.Api.Serve(ApiOperations.DeleteImageDraw,call => {
				_kit.Api.Documents.Remove("/imagedraws/"+call.Values[0]);
				return null;
			},call => "/imagedraws/"+call.Values[0]);
		}

		[TestCleanup]
		public void TestCleanup() {
			DrawingSaves.SetAsker(null);
			DrawingSaves.Settle();//nothing waits for the next test
			DrawingSaves.IsImmediate=false;
			_kit.Dispose();
		}

		private static B.ImageDraw Drawing(string segment="1,1;2,2") {
			return new B.ImageDraw { DocNum=81,DrawType=B.ImageDrawType.Pen,DrawingSegment=segment };
		}

		[TestMethod]
		public void ADrawing_IsStored_ChangedAndErased_ByItsNumber() {
			B.ImageDraw imageDraw=Drawing();
			B.ImageDraws.Insert(imageDraw);
			Assert.AreEqual(501,imageDraw.ImageDrawNum);
			imageDraw.DrawingSegment="1,1;3,3";
			B.ImageDraws.Update(imageDraw);
			Assert.AreEqual("1,1;3,3",(string?)_kit.Api.Documents["/imagedraws/501"]["DrawingSegment"]);
			B.ImageDraws.Delete(501);
			_kit.AssertRequests("POST /imagedraws","GET /imagedraws/501","PUT /imagedraws/501","GET /imagedraws/501","DELETE /imagedraws/501");
			Assert.IsFalse(DrawingSaves.Settle());
			Assert.AreEqual(0,_listAsked.Count);
		}

		///<summary>What is drawn while the API is away waits in its order, with a temporary number, and goes out when the user tries again; the first is not there twice.</summary>
		[TestMethod]
		public void WithoutAnAnswer_AllWait_InOrder_UntilTheUserTriesAgain() {
			_kit.Api.CountAnswersToLose=5;
			B.ImageDraw imageDraw=Drawing();
			B.ImageDraws.Insert(imageDraw);
			long numTemporary=imageDraw.ImageDrawNum;
			Assert.IsTrue(numTemporary<0);
			imageDraw.DrawingSegment="1,1;9,9";
			B.ImageDraws.Update(imageDraw);
			B.ImageDraws.Insert(Drawing("5,5;6,6"));
			_kit.Api.CountAnswersToLose=0;
			_queueAnswers.Enqueue(true);
			Assert.IsFalse(DrawingSaves.Settle(),"nothing was given up");
			Assert.AreEqual(1,_listAsked.Count);
			List<JsonObject> listStored=_kit.Api.Documents.Where(x => x.Key.StartsWith("/imagedraws/",StringComparison.Ordinal)).Select(x => x.Value).ToList();
			CollectionAssert.AreEquivalent(new[] { "1,1;9,9","5,5;6,6" },listStored.Select(x => (string)x["DrawingSegment"]!).ToArray());
			Assert.AreNotEqual(numTemporary,imageDraw.ImageDrawNum);
		}

		[TestMethod]
		public void GivenUp_NothingMoreIsSent_AndTheScreenIsToRead() {
			_kit.Api.CountAnswersToLose=50;
			B.ImageDraws.Insert(Drawing());
			B.ImageDraws.Insert(Drawing());
			_kit.TakeRequests();
			_queueAnswers.Enqueue(false);
			Assert.IsTrue(DrawingSaves.Settle());
			_kit.AssertRequests();
			_kit.Api.CountAnswersToLose=0;
			B.ImageDraws.Insert(Drawing());
			_kit.AssertRequests("POST /imagedraws");
		}

		[TestMethod]
		public void ARefusedDrawing_IsSaid_WhatWasDoneToItSinceGoesWithIt_AndTheOthersAreSaved() {
			int countFailed=0;
			EventHandler eventHandler=(sender,e) => countFailed++;
			DrawingSaves.Failed+=eventHandler;
			try {
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized for Image Edit");
				B.ImageDraws.Insert(Drawing());
				B.ImageDraws.Insert(Drawing("5,5;6,6"));
			}
			finally {
				DrawingSaves.Failed-=eventHandler;
			}
			Assert.AreEqual(1,countFailed);
			Assert.IsTrue(DrawingSaves.Settle());
			Assert.AreEqual("forbidden False",_listAsked.Single());
			Assert.AreEqual(1,_kit.Api.Documents.Count(x => x.Key.StartsWith("/imagedraws/",StringComparison.Ordinal)));
		}

		private static B.ImageDraw Typed(string text) {
			return new B.ImageDraw { DocNum=81,DrawType=B.ImageDrawType.Text,DrawText="10,20;"+text,FontSize=12 };
		}

		///<summary>TYPED-TEXT: the drawing goes from the screen, so what was typed is given with the question, as it was typed last.</summary>
		[TestMethod]
		public void ATextThatIsRefused_IsGivenToTheMessage() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized for Image Edit");
			B.ImageDraws.Insert(Typed("Watch this one; again in May"));
			Assert.IsTrue(DrawingSaves.Settle());
			Assert.AreEqual("Sampleton, Ann: Watch this one; again in May",_listTexts.Single());
		}

		///<summary>TYPED-TEXT: at a log-off by the program nobody is asked, and nothing waits for the next user.</summary>
		[TestMethod]
		public void AtAForcedLogOff_NothingIsAsked_AndWhatWaitsIsGivenUp() {
			_kit.Api.CountAnswersToLose=50;
			B.ImageDraw imageDraw=Typed("First");
			B.ImageDraws.Insert(imageDraw);
			imageDraw.DrawText="10,20;First, and more";
			B.ImageDraws.Update(imageDraw);
			B.ImageDraws.Insert(Drawing());
			_kit.TakeRequests();
			(int count,IReadOnlyList<string> listTexts)=DrawingSaves.GiveUp(TimeSpan.FromSeconds(5));
			Assert.AreEqual(2,count);
			Assert.AreEqual("Sampleton, Ann: First, and more",listTexts.Single());
			_kit.Api.CountAnswersToLose=0;
			Assert.IsFalse(DrawingSaves.Settle());
			_kit.AssertRequests();
			Assert.AreEqual(0,_listAsked.Count);
			Assert.AreEqual(0,DrawingSaves.GiveUp(TimeSpan.FromSeconds(5)).count);
		}

		///<summary>Its points, colour and place can be changed by hand; before, the program stopped with an error of its own and nothing was sent.</summary>
		[TestMethod]
		public void AFindingOfAnAnalysisService_IsChangedAsADrawing() {
			B.ImageDraw imageDraw=Drawing();
			B.ImageDraws.Insert(imageDraw);
			imageDraw.ImageAnnotVendor=B.EnumImageAnnotVendor.Pearl;//as the API has it
			_kit.TakeRequests();
			imageDraw.DrawingSegment="1,1;7,7";
			B.ImageDraws.Update(imageDraw);
			FormsKit.AssertJson("{'DrawingSegment':'1,1;7,7'}",_kit.GetBody());
			_kit.AssertRequests("GET /imagedraws/501","PUT /imagedraws/501");
			Assert.AreEqual(0,_listAsked.Count);
		}

		[TestMethod]
		public void AFindingOfAnAnalysisService_IsNeverAddedAsADrawing() {
			B.ImageDraw imageDraw=Drawing();
			imageDraw.ImageAnnotVendor=B.EnumImageAnnotVendor.Pearl;
			Assert.ThrowsExactly<InvalidOperationException>(() => B.ImageDraws.Insert(imageDraw));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.ImageDraws.DeleteByDocNum(81));
			_kit.AssertRequests();
		}

		[TestMethod]
		public void Adjustments_SendOnlyWhatChanged_AndSayWhetherItWasSaved() {
			bool isSaved=true;
			_kit.Api.Serve(ApiOperations.SaveImageAdjustments,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["DocNum"]=81,["Saved"]=isSaved,
				["Refused"]=isSaved ? null : "signed" }) });
			B.Document documentOld=new B.Document { DocNum=81,PatNum=11,DateCreated=FormsKit.DateTimeNow,WindowingMin=0,WindowingMax=255,Signature="",FileName="a.jpg" };
			B.Document document=documentOld.Copy();
			document.WindowingMin=10;
			B.ImageAdjustSettings imageAdjustSettings=new B.ImageAdjustSettings { Gamma=1.2 };
			Assert.IsTrue(B.ImageEnhance.Save(document,documentOld,imageAdjustSettings,imageAdjustSettings,11,""));
			FormsKit.AssertJson("{'WindowingMin':10,'WindowingMax':255,'DocNum':81}",_kit.GetBody()["Items"]![0]);
			Assert.IsTrue(B.ImageEnhance.Save(documentOld,documentOld,null,imageAdjustSettings,11,""));
			FormsKit.AssertJson("{'Filters':{'Gamma':1.2,'Sharpen':0,'Smooth':'Off','IsAutoContrast':false,'IsInverted':false},'DocNum':81}",_kit.GetBody()["Items"]![0]);
			isSaved=false;
			Assert.IsFalse(B.ImageEnhance.Save(document,documentOld,null,null,11,""));
			Assert.IsTrue(B.ImageEnhance.Save(documentOld,documentOld,null,null,11,""),"nothing changed, nothing sent");
			_kit.AssertRequests("POST /documents/Adjustments","POST /documents/Adjustments","POST /documents/Adjustments");
		}
	}
}
