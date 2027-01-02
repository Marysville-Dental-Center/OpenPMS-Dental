// The windows Before and After and Share with Patient without their windows: what they show, what each press sends, and what is never sent without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.ImageShares;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class BeforeAfterModelTests {
		private static readonly CancellationToken _none=CancellationToken.None;

		private static (BeforeAfterModel model,FakeImageSharing fake) Make(params Comparison[] arrayComparisons) {
			FakeImageSharing fakeImageSharing=new FakeImageSharing();
			return (new BeforeAfterModel(FakeImageSharing.MakeData(arrayComparisons.Length==0 ? new[] { FakeImageSharing.MakeComparison() } : arrayComparisons),FakeImageSharing.AllRights,fakeImageSharing),fakeImageSharing);
		}

		[TestMethod]
		public async Task OnePress_SharesWhatTheServerMade_WithTheNamedPerson() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make();
			Assert.AreEqual("Share with Ines Demo",model.GetMainButton());
			Assert.AreEqual(ShareTexts.MadeByItself,model.GetStatus());
			Assert.IsFalse(model.IsShared);
			Assert.AreEqual(0,fake.ListSaves.Count,"Nothing is sent by opening it.");
			await model.PressMainAsync(true,_none);
			(long patNum,List<ShareItem> listItems,bool isNotify,Guid key)=fake.ListSaves.Single();
			Assert.AreEqual(912,patNum);
			Assert.IsTrue(isNotify);
			Assert.AreEqual(new ShareItem(ShareDo.Share) { ComparisonNum=41,Version="v1",Caption="" },listItems.Single(),"By its number and version: what was seen is what is shared.");
			Assert.IsTrue(model.IsShared);
			Assert.IsFalse(model.CanPutAway,"One that is shared is stopped first.");
			await model.PressMainAsync(true,_none);
			Assert.AreEqual(1,fake.ListSaves.Count,"Nothing is left to share.");
			await model.StopAsync(_none);
			Assert.AreEqual(ShareDo.Stop,fake.ListSaves[1].listItems.Single().Do);
			Assert.IsFalse(model.IsShared);
		}

		///<summary>An image of it was changed afterwards: the patient sees the earlier picture, until it is shared again.</summary>
		[TestMethod]
		public async Task OneThatHasChangedSince_CanBeSharedAgain() {
			foreach(bool hasChanged in new[] { false,true }) {
				FakeImageSharing fake=new FakeImageSharing();
				BeforeAfterData data=new BeforeAfterData(new SharePatient(912,"Ines Demo",47),new[] { new PortalReader(912,"Ines Demo",true,NoticeWay.Email) },new[] { FakeImageSharing.MakeComparison() },
					new[] { new SharedImage { ShareNum=1,ComparisonNum=41,HasChanged=hasChanged } });
				BeforeAfterModel model=new BeforeAfterModel(data,FakeImageSharing.AllRights,fake);
				Assert.AreEqual(hasChanged,model.IsMainButtonEnabled);
				await model.PressMainAsync(false,_none);
				Assert.AreEqual(hasChanged ? 1 : 0,fake.ListSaves.Count);
				Assert.IsTrue(model.IsShared);
			}
		}

		[TestMethod]
		public async Task SeveralViews_AreSharedWithOnePress() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make(FakeImageSharing.MakeComparison(41,setNum:7,title:"Front"),FakeImageSharing.MakeComparison(42,setNum:7,title:"Left",docNumBefore:68),
				FakeImageSharing.MakeComparison(43,setNum:7,title:"Right",docNumBefore:78));
			Assert.AreEqual("Share all 3 with Ines Demo",model.GetMainButton());
			model.Select(1);
			await model.PutAwayAsync(_none);
			Assert.AreEqual(new ShareItem(ShareDo.PutAway) { ComparisonNum=42,Version="v1" },fake.ListSaves[0].listItems.Single());
			Assert.AreEqual("Share all 2 with Ines Demo",model.GetMainButton());
			await model.PressMainAsync(false,_none);
			CollectionAssert.AreEqual(new long[] { 41,43 },fake.ListSaves[1].listItems.Select(x => x.ComparisonNum).ToArray());
			Assert.IsFalse(fake.ListSaves[1].isNotify);
		}

		[TestMethod]
		public async Task PutAway_TheLastOne_ClosesTheWindow() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			Assert.AreEqual("Put Away",model.GetPutAwayButton());
			await model.PutAwayAsync(_none);
			Assert.IsTrue(model.IsEmpty);
		}

		[TestMethod]
		public async Task AChange_GoesWhole_AndBringsTheButtonBack() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make();
			await model.PressMainAsync(true,_none);
			ComparisonFrame frameBefore=model.Shown.Before.Frame;
			model.Zoom(1.02);
			Assert.AreEqual(frameBefore,model.Shown.Before.Frame,"Only the picture that was chosen to be moved.");
			Assert.AreEqual(ComparisonLinedUpBy.Person,model.Shown.LinedUpBy);
			Assert.AreEqual(ComparisonState.Made,model.Shown.State);
			Assert.IsFalse(model.IsShared,"The patient sees another one than is here.");
			await model.SaveWithoutSharingAsync(_none);
			ShareItem shareItem=fake.ListSaves[1].listItems.Single();
			Assert.AreEqual(ShareDo.SaveComparison,shareItem.Do);
			Assert.AreEqual(41,shareItem.Comparison!.ComparisonNum);
			Assert.IsFalse(fake.ListSaves[1].isNotify);
			Assert.IsFalse(model.IsChanged);
		}

		[TestMethod]
		public void WordsAlone_DontSayThatAPersonLinedThemUp() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			model.SetTitle(" Your new crown ");
			Assert.AreEqual("Your new crown",model.Shown.Title);
			Assert.AreEqual(ComparisonLinedUpBy.Server,model.Shown.LinedUpBy);
			Assert.IsTrue(model.IsChanged);
			model.SetLabel(BeforeAfterSide.Before,"  ");
			Assert.AreEqual("Before",model.Shown.Before.Label,"A label is never empty.");
		}

		[TestMethod]
		public void Swap_TakesTheOtherPictureForTheBefore_AndLeavesTheLabels() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			model.Swap();
			Assert.AreEqual(61,model.Shown.Before.DocNum);
			Assert.AreEqual("Before",model.Shown.Before.Label);
			Assert.AreEqual(FakeImageSharing.FrameAfter,model.Shown.Before.Frame,"How it lies goes with the picture.");
			Assert.AreEqual(58,model.Shown.After.DocNum);
			Assert.AreEqual("After",model.Shown.After.Label);
		}

		[TestMethod]
		public async Task TwoPlacesInEachPicture_LineThemUp() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make(FakeImageSharing.MakeComparison(isSure:false));
			StringAssert.Contains(model.GetStatus(),"Not sure that they lie right.");
			Assert.IsTrue(model.IsMainButtonEnabled,"What looks right to a person can be shared.");
			model.StartMarking();
			Assert.IsFalse(model.IsMainButtonEnabled);
			await model.MarkAsync(BeforeAfterSide.Before,0.1,0.2,_none);
			StringAssert.EndsWith(model.GetStatus(),"Place 1 of 2, now in the right one.");
			await model.MarkAsync(BeforeAfterSide.Before,0.15,0.2,_none);//corrected
			await model.MarkAsync(BeforeAfterSide.After,0.3,0.4,_none);
			await model.MarkAsync(BeforeAfterSide.After,0.7,0.4,_none);
			Assert.AreEqual(0,fake.ListLinedUp.Count);
			await model.MarkAsync(BeforeAfterSide.Before,0.6,0.2,_none);
			CollectionAssert.AreEqual(new[] { new MarkedPlace(0.15,0.2,0.3,0.4),new MarkedPlace(0.6,0.2,0.7,0.4) },fake.ListLinedUp.Single().ToArray());
			Assert.IsFalse(model.IsMarking);
			Assert.AreEqual("Lined up by the places you marked.",model.GetStatus());
			Assert.AreEqual(41,model.Shown.ComparisonNum,"It is still the same one.");
			Assert.AreEqual(0,fake.ListSaves.Count,"Nothing is kept by lining up.");
			//A third place makes it truer: the first two are still there.
			model.StartMarking();
			await model.MarkAsync(BeforeAfterSide.Before,0.5,0.8,_none);
			await model.MarkAsync(BeforeAfterSide.After,0.5,0.9,_none);
			Assert.AreEqual(3,fake.ListLinedUp[1].Count);
			model.StartMarking();
			model.CancelMarking();
			model.StartMarking();
			Assert.AreEqual(0,model.GetMarks(BeforeAfterSide.Before).Count,"Cancel forgets them.");
		}

		[TestMethod]
		public async Task OneThatTheServerIsntSureOf_IsNeverSharedAlongWithOthers() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make(FakeImageSharing.MakeComparison(41,setNum:7),FakeImageSharing.MakeComparison(42,isSure:false,setNum:7,docNumBefore:68),FakeImageSharing.MakeComparison(43,setNum:7,docNumBefore:78));
			Assert.AreEqual("Share all 3 with Ines Demo",model.GetMainButton());
			Assert.IsFalse(model.IsMainButtonEnabled);
			StringAssert.Contains(model.GetWhyNot(),"Please look first at");
			await model.PressMainAsync(true,_none);
			Assert.AreEqual(0,fake.ListSaves.Count);
			model.Select(1);
			Assert.AreEqual("Share with Ines Demo",model.GetMainButton());
			await model.PressMainAsync(true,_none);
			Assert.AreEqual(42,fake.ListSaves.Single().listItems.Single().ComparisonNum,"By itself, by who looked at it.");
			model.Select(0);
			Assert.AreEqual("",model.GetWhyNot());
			await model.PressMainAsync(true,_none);
			CollectionAssert.AreEqual(new long[] { 41,43 },fake.ListSaves[1].listItems.Select(x => x.ComparisonNum).ToArray());
			Assert.IsTrue(model.IsShared);
			Assert.AreEqual("Stop Sharing All 3",model.GetStopButton());
		}

		///<summary>Another title, or two places that did not help the server, leave an unsure one unsure. Who moves it by hand has decided.</summary>
		[TestMethod]
		public async Task Words_AndPlacesThatDidNotHelp_LeaveItToLookAt() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make(FakeImageSharing.MakeComparison(41,setNum:7),FakeImageSharing.MakeComparison(42,isSure:false,setNum:7,docNumBefore:68));
			model.Select(1);
			model.SetTitle("Your crown");
			Assert.IsTrue(model.Shown.IsToLookAt);
			fake.LineUpWaiting=new TaskCompletionSource<Comparison>();
			fake.LineUpWaiting.SetResult(FakeImageSharing.MakeComparison(0,isSure:false,docNumBefore:68));
			model.StartMarking();
			foreach(double x in new[] { 0.2,0.7 }) {
				await model.MarkAsync(BeforeAfterSide.Before,x,0.4,_none);
				await model.MarkAsync(BeforeAfterSide.After,x,0.4,_none);
			}
			Assert.IsTrue(model.Shown.IsToLookAt);
			model.Select(0);
			Assert.IsFalse(model.IsMainButtonEnabled);
			model.Select(1);
			model.Zoom(1.1);
			Assert.IsFalse(model.Shown.IsToLookAt);
			model.Select(0);
			Assert.IsTrue(model.IsMainButtonEnabled);
		}

		///<summary>Two images were lined up, and one of them was cropped in Imaging before Share was pressed: nobody has seen what would go out.</summary>
		[TestMethod]
		public async Task AnImageThatWasChangedMeanwhile_StopsTheSharing_AndIsLinedUpAnew() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make(FakeImageSharing.MakeComparison(0).With(x => x.Title="Mine"));
			fake.HashSetChanged.Add(61);
			model.Zoom(2);
			await Assert.ThrowsExactlyAsync<SourceChangedException>(() => model.PressMainAsync(true,_none));
			Assert.AreEqual(1,fake.CountRefused);
			Assert.AreEqual("etag-61",fake.ListSaves[0].listItems.Single().Comparison!.After.SourceVersion,"The one that staff saw.");
			Assert.AreEqual(1,fake.ListLinedUp.Count);
			Assert.AreEqual(FakeImageSharing.FrameAfter,model.Shown.After.Frame,"As the server lies it on the picture that is there now.");
			Assert.AreEqual("Mine",model.Shown.Title);
			Assert.AreEqual("changed-61",model.Shown.After.SourceVersion);
			await model.PressMainAsync(true,_none);
			Assert.AreEqual(1,fake.CountRefused);
			Assert.AreEqual(2,fake.ListSaves.Count);
			Assert.AreNotEqual(fake.ListSaves[0].key,fake.ListSaves[1].key);
			Assert.IsNotNull(model.GetShared(model.Shown));
		}

		///<summary>The server says it of one that is kept: the next press is not the old one again.</summary>
		[TestMethod]
		public async Task OneThatTheServerRefusesAsChanged_IsReadAgain() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make();
			fake.ExceptionNext=new SourceChangedException("changed");
			fake.DataNow=FakeImageSharing.MakeData(FakeImageSharing.MakeComparison().With(x => {
				x.Version="v9";
				x.Doubt=ComparisonDoubt.ImageChanged;
			}));
			await Assert.ThrowsExactlyAsync<SourceChangedException>(() => model.PressMainAsync(true,_none));
			Assert.AreEqual("v9",model.Shown.Version);
			StringAssert.Contains(ShareTexts.GetDoubt(model.Shown.Doubt),"was changed since");
			await model.PressMainAsync(true,_none);
			Assert.AreEqual("v9",fake.ListSaves[1].listItems.Single().Comparison!.Version,"It is shared again only when it is saved again: so whole.");
			Assert.AreNotEqual(fake.ListSaves[0].key,fake.ListSaves[1].key);
			fake.ExceptionNext=new SourceChangedException("changed");
			fake.DataNow=FakeImageSharing.MakeData(FakeImageSharing.MakeComparison(99));
			model.Zoom(2);
			await Assert.ThrowsExactlyAsync<SourceChangedException>(() => model.PressMainAsync(true,_none));
			Assert.IsTrue(model.IsEmpty,"Gone meanwhile.");
		}

		///<summary>Only Save, of one that the patient sees: what they see is the one before, whatever the answer names.</summary>
		[TestMethod]
		public async Task OnlySave_OfASharedOne_SaysThatThePatientSeesAnother() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			await model.PressMainAsync(true,_none);
			model.SetCaption("Your new crown");
			await model.SaveWithoutSharingAsync(_none);
			Assert.IsTrue(model.GetShared(model.Shown)!.HasChanged);
			Assert.IsTrue(model.IsMainButtonEnabled);
		}

		[TestMethod]
		public void Undo_TakesBackOneStep_AndADragIsOne() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			Assert.IsFalse(model.CanUndo);
			Comparison comparisonFirst=model.Shown;
			for(int i=0;i<20;i++) {
				model.Move(0.01,0);
			}
			model.EndStep();
			Comparison comparisonMoved=model.Shown;
			model.Turn(0.1);
			model.Turn(0.1);
			model.Undo();
			Assert.AreEqual(comparisonMoved,model.Shown);
			Assert.IsTrue(model.IsChanged);
			model.Undo();
			Assert.AreEqual(comparisonFirst,model.Shown);
			Assert.IsFalse(model.IsChanged,"As it is kept: nothing to save.");
			Assert.IsFalse(model.CanUndo);
		}

		[TestMethod]
		public async Task Reset_GoesBackToTheServersProposal_AndKeepsTheWords() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make();
			model.SetTitle("Your crown");
			model.Zoom(2);
			model.SetShape(1);
			await model.ResetAsync(_none);
			Assert.AreEqual(FakeImageSharing.FrameAfter,model.Shown.After.Frame);
			Assert.AreEqual(4/3d,model.Shown.AspectRatio,1e-9);
			Assert.AreEqual(ComparisonLinedUpBy.Server,model.Shown.LinedUpBy);
			Assert.AreEqual("Your crown",model.Shown.Title);
			Assert.AreEqual(0,fake.ListLinedUp.Count,"It is known here.");
		}

		[TestMethod]
		public void AnotherShape_LiesWithinTheFrameBefore_InBothPictures() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			model.SetShape(1);//narrower: as high as before
			Assert.AreEqual(FakeImageSharing.FrameBefore.Width*0.75,model.Shown.Before.Frame.Width,1e-9);
			Assert.AreEqual(FakeImageSharing.FrameAfter.Width*0.75,model.Shown.After.Frame.Width,1e-9);
			double widthNarrow=model.Shown.Before.Frame.Width;
			model.SetShape(16/9d);//wider: as wide as before
			Assert.AreEqual(widthNarrow,model.Shown.Before.Frame.Width,1e-9);
			Assert.AreEqual(16/9d,model.Shown.AspectRatio,1e-9);
			model.SetMoving(MovingPart.Both);
			ComparisonFrame frameBefore=model.Shown.Before.Frame;
			ComparisonFrame frameAfter=model.Shown.After.Frame;
			model.Zoom(2);
			Assert.AreEqual(frameBefore.Width/2,model.Shown.Before.Frame.Width,1e-9);
			Assert.AreEqual(frameAfter.Width/2,model.Shown.After.Frame.Width,1e-9);
		}

		#region What Imaging shows at its top
		[TestMethod]
		public void TheNewestReadySet_StandsAtTheTop_NotWhatIsShared_MadeByAPersonOrUnsure() {
			Comparison older=FakeImageSharing.MakeComparison(31);
			older=older.With(x => x.After=older.After.With(y => y.DateCreated=new DateTime(2026,6,1)));
			Comparison front=FakeImageSharing.MakeComparison(41,setNum:7);
			Comparison left=FakeImageSharing.MakeComparison(42,setNum:7);
			Comparison unsure=FakeImageSharing.MakeComparison(43,isSure:false,setNum:7);
			Comparison byPerson=FakeImageSharing.MakeComparison(44).With(x => x.State=ComparisonState.Made);
			Comparison[] arrayAll={ older,front,left,unsure,byPerson };
			CollectionAssert.AreEqual(new[] { front,left },ReadyPicker.GetReady(arrayAll,Array.Empty<SharedImage>()));
			CollectionAssert.AreEqual(new[] { unsure },ReadyPicker.GetToLookAt(arrayAll,Array.Empty<SharedImage>()));
			SharedImage[] arrayShares={ new SharedImage { ShareNum=1,ComparisonNum=41 },new SharedImage { ShareNum=2,ComparisonNum=42 },new SharedImage { ShareNum=3,ComparisonNum=31,IsEnded=true } };
			CollectionAssert.AreEqual(new[] { older },ReadyPicker.GetReady(arrayAll,arrayShares),"One whose sharing was ended is ready again.");
			Assert.AreEqual(0,ReadyPicker.GetReady(new[] { byPerson,unsure },Array.Empty<SharedImage>()).Count);
		}
		#endregion

		[TestMethod]
		public async Task LiningUpAgain_AfterASwap_GivesEachPictureItsOwnFrame() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			model.Swap();
			model.Zoom(3);
			await model.ResetAsync(_none);//the server is asked anew, and takes the older one for the before, whatever was asked
			Assert.AreEqual(61,model.Shown.Before.DocNum);
			Assert.AreEqual(FakeImageSharing.FrameAfter,model.Shown.Before.Frame);
			Assert.AreEqual(FakeImageSharing.FrameBefore,model.Shown.After.Frame);
		}

		[TestMethod]
		public async Task WhileTheServerWorks_NothingCanBePressed() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make();
			model.Swap();//its proposal was for the other way round
			fake.LineUpWaiting=new TaskCompletionSource<Comparison>();
			Task taskLineUp=model.ResetAsync(_none);
			Assert.IsTrue(model.IsBusy);
			Assert.IsFalse(model.IsMainButtonEnabled);
			await model.PressMainAsync(true,_none);
			Assert.AreEqual(0,fake.ListSaves.Count);
			fake.LineUpWaiting.SetException(new InvalidOperationException("x"));
			await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => taskLineUp);
			Assert.IsFalse(model.IsBusy);
			Assert.AreEqual(ComparisonLinedUpBy.Server,model.Shown.LinedUpBy,"Without an answer it stays as it was.");
		}

		[TestMethod]
		public async Task ASecondTry_IsTheSamePress_AndAnotherContentIsNot() {
			(BeforeAfterModel model,FakeImageSharing fake)=Make();
			for(int i=0;i<2;i++) {
				fake.ExceptionNext=new InvalidOperationException("no answer");
				await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => model.PressMainAsync(true,_none));
			}
			Assert.AreEqual(fake.ListSaves[0].key,fake.ListSaves[1].key);
			Assert.IsFalse(model.IsShared);
			model.Flip();
			await model.PressMainAsync(true,_none);
			Assert.AreNotEqual(fake.ListSaves[0].key,fake.ListSaves[2].key);
			Assert.IsTrue(model.IsShared);
		}

		[TestMethod]
		public async Task WithoutThePermission_ItIsSaved_NotShared() {
			FakeImageSharing fakeImageSharing=new FakeImageSharing();
			BeforeAfterModel model=new BeforeAfterModel(FakeImageSharing.MakeData(FakeImageSharing.MakeComparison()),new ShareRights(false,false,true),fakeImageSharing);
			Assert.AreEqual("Save",model.GetMainButton());
			Assert.IsFalse(model.IsMainButtonEnabled,"Nothing to save: it is kept as it is.");
			StringAssert.Contains(model.GetWhyNot(),"Share Images With Patients");
			model.Turn(1);
			Assert.IsTrue(model.IsMainButtonEnabled);
			await model.PressMainAsync(true,_none);
			Assert.AreEqual(ShareDo.SaveComparison,fakeImageSharing.ListSaves.Single().listItems.Single().Do);
			Assert.IsFalse(fakeImageSharing.ListSaves.Single().isNotify);
		}

		[TestMethod]
		public void ABlackEdge_IsSaid() {
			(BeforeAfterModel model,FakeImageSharing _)=Make();
			model.Zoom(0.3);
			StringAssert.Contains(model.GetStatus(),"An edge stays black.");
		}

		#region Who sees it
		private static PortalReader Reader(long patNum,string name,bool canSignIn=true,NoticeWay noticeWay=NoticeWay.Email,string noNotice="") {
			return new PortalReader(patNum,name,canSignIn,noticeWay,noNotice);
		}

		[TestMethod]
		public void TheButtonAndTheLineNameEverybody() {
			SharePatient sharePatient=new SharePatient(913,"Theo Demo",9);
			PortalReader[] arrayParent={ Reader(913,"Theo Demo",false,NoticeWay.None),Reader(912,"Ines Demo") };
			Assert.AreEqual("Share with Ines Demo",ShareTexts.GetShareButton(sharePatient,arrayParent));
			Assert.AreEqual("Ines Demo will see it in the patient portal. Theo Demo can't sign in yet.",ShareTexts.GetWhoSees(sharePatient,arrayParent));
			PortalReader[] arrayBoth={ Reader(913,"Theo Demo"),Reader(912,"Ines Demo") };
			Assert.AreEqual("Share with Theo Demo and Ines Demo",ShareTexts.GetShareButton(sharePatient,arrayBoth),"Both will see it, so both stand on the button.");
			PortalReader[] arrayThree={ Reader(913,"Theo Demo"),Reader(912,"Ines Demo"),Reader(914,"Ana Demo") };
			Assert.AreEqual("Share with Theo Demo and 2 others",ShareTexts.GetShareButton(sharePatient,arrayThree));
			Assert.AreEqual("Theo Demo, Ines Demo and Ana Demo will see it in the patient portal.",ShareTexts.GetWhoSees(sharePatient,arrayThree));
			PortalReader[] arrayNobody={ Reader(913,"Theo Demo",false,NoticeWay.None) };
			Assert.AreEqual("Share with Theo Demo",ShareTexts.GetShareButton(sharePatient,arrayNobody));
			StringAssert.Contains(ShareTexts.GetWhoSees(sharePatient,arrayNobody),"nobody can sign in yet");
		}

		[TestMethod]
		public void WhoCantBeTold_HasNoBox_ButTheReason() {
			Assert.AreEqual("Tell the patient by e-mail",ShareTexts.GetTell(new SharePatient(1,"A",9),new[] { Reader(1,"A") },out string whyNot));
			Assert.AreEqual("",whyNot);
			Assert.AreEqual("Tell Theo Demo by e-mail",ShareTexts.GetTell(new SharePatient(1,"A",9),new[] { Reader(2,"Theo Demo") },out string _),"The patient is a child.");
			Assert.AreEqual("Tell them by e-mail and text",ShareTexts.GetTell(new SharePatient(1,"A",9),new[] { Reader(1,"A"),Reader(2,"B",noticeWay:NoticeWay.Text) },out _));
			Assert.AreEqual("",ShareTexts.GetTell(new SharePatient(1,"A",9),new[] { Reader(1,"A",noticeWay:NoticeWay.None,noNotice:"they don't want e-mails.") },out whyNot));
			Assert.AreEqual("No message is sent: they don't want e-mails.",whyNot);
		}
		#endregion

		#region Share with Patient
		[TestMethod]
		public async Task AnImageIsSharedOnlyAfterItsPictureWasSeen() {
			FakeImageSharing fakeImageSharing=new FakeImageSharing();
			SharePatientModel model=new SharePatientModel(new SharePatient(912,"Ines Demo",47),new[] { Reader(912,"Ines Demo") },
				new[] { new ImageToShare(61,0,"Smile"),new ImageToShare(0,5,"4 bitewings") { HasDrawings=true } },fakeImageSharing);
			Assert.IsFalse(model.CanShare);
			Assert.IsNull(await model.ShareAsync(true,_none));
			model.TakePicture(model.Items[0],"a");
			Assert.IsFalse(model.CanShare,"The other one was not seen.");
			model.TakePicture(model.Items[1],"b");
			model.Items[0].Caption=" Your new tooth ";
			StringAssert.Contains(model.GetDrawingsNote(),"drawn on an image");
			Assert.IsNotNull(await model.ShareAsync(true,_none));
			CollectionAssert.AreEqual(new[] { new ShareItem(ShareDo.Share) { DocNum=61,Caption="Your new tooth",SourceVersion="a" },new ShareItem(ShareDo.Share) { MountNum=5,Caption="",SourceVersion="b" } },
				fakeImageSharing.ListSaves.Single().listItems);
		}

		[TestMethod]
		public async Task AnImageThatChangedMeanwhile_HasToBeSeenAgain() {
			FakeImageSharing fakeImageSharing=new FakeImageSharing { ExceptionNext=new SourceChangedException("changed") };
			SharePatientModel model=new SharePatientModel(new SharePatient(912,"Ines Demo",47),new[] { Reader(912,"Ines Demo") },new[] { new ImageToShare(61,0,"Smile") },fakeImageSharing);
			model.TakePicture(model.Items[0],"a");
			await Assert.ThrowsExactlyAsync<SourceChangedException>(() => model.ShareAsync(true,_none));
			Assert.IsFalse(model.CanShare);
			model.TakePicture(model.Items[0],"a2");
			Assert.IsTrue(model.CanShare);
		}
		#endregion
	}
}
