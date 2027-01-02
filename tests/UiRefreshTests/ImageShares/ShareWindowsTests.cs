// The windows Before and After and Share with Patient as windows: Enter shares nothing unless the button has the focus, and no picture, no Share. Not shown, no server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ImageShares;
using UiRefreshTests.Scan;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class ShareWindowsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static T Get<T>(object target,string name) {
			return (T)target.GetType().GetField(name,FLAGS)!.GetValue(target)!;
		}

		private static void Run(bool hasPictures,Action<FormBeforeAndAfter,BeforeAfterModel,FakeImageSharing> action) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FakeImageSharing fakeImageSharing=new FakeImageSharing { HasPictures=hasPictures };
				BeforeAfterModel beforeAfterModel=new BeforeAfterModel(FakeImageSharing.MakeData(FakeImageSharing.MakeComparison()),FakeImageSharing.AllRights,fakeImageSharing);
				using FormBeforeAndAfter form=new FormBeforeAndAfter(beforeAfterModel,fakeImageSharing);
				WindowBuilder.LoadWithoutShow(form,WindowBuilder.GetLayoutManager(form));
				form.FillAll();
				action(form,beforeAfterModel,fakeImageSharing);
			});
		}

		[TestMethod]
		public void TheNameStandsOnTheButton_AndWithoutItsPicturesItCantBePressed() {
			Run(true,(form,model,fake) => {
				OpenPmsDental.UI.Button butMain=Get<OpenPmsDental.UI.Button>(form,"butMain");
				Assert.AreEqual("Share with Ines Demo",butMain.Text);
				Assert.IsTrue(butMain.Enabled);
				Assert.AreEqual(0,fake.ListSaves.Count,"Opening it shares nothing.");
			});
			Run(false,(form,model,fake) => {
				Assert.IsFalse(Get<OpenPmsDental.UI.Button>(form,"butMain").Enabled,"Nobody shares what they have not seen.");
				StringAssert.Contains(Get<Label>(form,"labelStatus").Text,"The pictures can't be shown now.");
			});
		}

		///<summary>Once it is shared there is no Put Away beside Adjust, which then is as wide as the button above it; and the line above that button has the usual gap.</summary>
		[TestMethod]
		public void Adjust_Alone_IsAsWideAsTheButtonAboveIt() {
			Run(true,(form,model,fake) => {
				Control butAdjust=Get<Control>(form,"butAdjust");
				Assert.IsTrue(butAdjust.Right<Get<Control>(form,"butPutAway").Left);
				model.PressMainAsync(true,CancellationToken.None).Wait();
				form.FillAll();
				Control butStop=Get<Control>(form,"butStop");
				Assert.AreEqual((butStop.Left,butStop.Width),(butAdjust.Left,butAdjust.Width));
				Assert.AreEqual(butAdjust.Top-butStop.Bottom,butStop.Top-Get<Control>(form,"labelSince").Bottom);
			});
		}

		///<summary>Three views stand in one row where a slider that is a little narrower makes room for the third; in a much narrower window they don't.</summary>
		[TestMethod]
		public void ThreeViews_StandInOneRow_WhereLittleIsMissing() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				foreach(float scale in new[] { 1f,1.5f }) {
					int Scale(int val) => (int)Math.Round(val*scale);
					using ControlReady controlReady=new ControlReady(new FakeImageSharing(),Scale) { Width=Scale(1000) };
					controlReady.SetData(FakeImageSharing.MakeData(Enumerable.Range(0,3).Select(x => FakeImageSharing.MakeComparison(41+x,setNum:7,docNumBefore:58+10*x)).ToArray()),FakeImageSharing.AllRights);
					foreach((int width,int countInRow) in new[] { (1000,3),(940,2),(1400,3) }) {
						controlReady.Size=new Size(Scale(width),controlReady.GetHeightNeeded(Scale(width)));
						controlReady.PerformLayout();
						ControlViews controlViews=Get<ControlViews>(controlReady,"controlViews");
						Assert.AreEqual(countInRow,Math.Min(3,controlViews.GetCountInRow(controlViews.Width)),width+" at "+scale);
						Assert.IsTrue(controlViews.Right<=controlReady.Width,width+" at "+scale);
						Assert.IsTrue(Get<Control>(controlReady,"controlBeforeAfter").Width>=Scale(280),width+" at "+scale);
						foreach(string name in new[] { "labelWho","butShare","butPutAway","labelMadeBy" }) {
							Assert.IsFalse(Get<Control>(controlReady,name).Bounds.IntersectsWith(controlViews.Bounds),name+" "+width+" at "+scale);
						}
					}
				}
			});
		}

		[TestMethod]
		public void Enter_InAField_SharesNothing() {
			StaRunner.Run(() => {
				foreach(bool isButton in new[] { false,true }) {
					using Form form=new Form();
					using OpenPmsDental.UI.GroupBox groupBox=new OpenPmsDental.UI.GroupBox();
					using TextBox textBox=new TextBox();
					using OpenPmsDental.UI.Button button=new OpenPmsDental.UI.Button();
					groupBox.Controls.Add(textBox);
					groupBox.Controls.Add(button);
					form.Controls.Add(groupBox);
					form.ActiveControl=groupBox;
					groupBox.ActiveControl=isButton ? (Control)button : textBox;
					MethodInfo methodInfo=typeof(FormBeforeAndAfter).Assembly.GetType("OpenPmsDental.ImageShares.ShareKeys")!.GetMethod("IsEnterBesideAButton")!;
					Assert.AreEqual(!isButton,methodInfo.Invoke(null,new object[] { form,Keys.Enter }));
					Assert.AreEqual(false,methodInfo.Invoke(null,new object[] { form,Keys.Escape }));
				}
			});
			foreach(Type type in new[] { typeof(FormBeforeAndAfter),typeof(FormShareWithPatient) }) {
				Assert.AreEqual(type,type.GetMethod("ProcessDialogKey",FLAGS)!.DeclaringType,type.Name+" asks ShareKeys.");
			}
		}

		[TestMethod]
		public void WhatIsTyped_IsPartOfWhatIsShared() {
			Run(true,(form,model,fake) => {
				form.GetType().GetField("_isAdjusting",FLAGS)!.SetValue(form,true);
				form.FillAll();
				Get<TextBox>(form,"textCaption").Text="Your new crown";
				form.GetType().GetMethod("butMain_Click",FLAGS)!.Invoke(form,new object?[] { null,EventArgs.Empty });
				ShareItem shareItem=fake.ListSaves.Single().listItems.Single();
				Assert.AreEqual("Your new crown",shareItem.Caption);
				Assert.AreEqual("Your new crown",shareItem.Comparison!.Caption);
				Assert.IsTrue(form.IsSaved);
			});
		}

		private static OpenPmsDental.UI.Button Press(object form,string name) {
			OpenPmsDental.UI.Button button=Get<OpenPmsDental.UI.Button>(form,name);
			form.GetType().GetMethod(name+"_Click",FLAGS)!.Invoke(form,new object?[] { null,EventArgs.Empty });
			return button;
		}

		///<summary>One press shares all the views of a set: every one of them is seen first, and one that did not come keeps the others.</summary>
		[TestMethod]
		public void ShareAll_WaitsForThePictureOfEveryView() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FakeImageSharing fakeImageSharing=new FakeImageSharing();
				fakeImageSharing.HashSetMissing.Add(68);
				BeforeAfterModel beforeAfterModel=new BeforeAfterModel(FakeImageSharing.MakeData(FakeImageSharing.MakeComparison(41,setNum:7),FakeImageSharing.MakeComparison(42,setNum:7,docNumBefore:68)),FakeImageSharing.AllRights,fakeImageSharing);
				using FormBeforeAndAfter form=new FormBeforeAndAfter(beforeAfterModel,fakeImageSharing);
				WindowBuilder.LoadWithoutShow(form,WindowBuilder.GetLayoutManager(form));
				form.FillAll();
				Assert.AreEqual("Share all 2 with Ines Demo",Get<OpenPmsDental.UI.Button>(form,"butMain").Text);
				Assert.IsFalse(Get<OpenPmsDental.UI.Button>(form,"butMain").Enabled);
				StringAssert.Contains(Get<Label>(form,"labelWhyNot").Text,"Not every view can be shown now");
				fakeImageSharing.HashSetMissing.Clear();
				form.GetType().GetMethod("controlViews_ViewChosen",FLAGS)!.Invoke(form,new object?[] { null,1 });
				Assert.AreEqual(1,beforeAfterModel.IdxShown);
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(form,"butMain").Enabled,"It was asked for again.");
				using ControlReady controlReady=new ControlReady(fakeImageSharing,x => x) { Width=1000 };
				fakeImageSharing.HashSetMissing.Add(68);
				controlReady.SetData(FakeImageSharing.MakeData(FakeImageSharing.MakeComparison(41,setNum:7),FakeImageSharing.MakeComparison(42,setNum:7,docNumBefore:68)),FakeImageSharing.AllRights);
				Assert.IsFalse(Get<OpenPmsDental.UI.Button>(controlReady,"butShare").Enabled);
				StringAssert.Contains(Get<Label>(controlReady,"labelWho").Text,"Ines Demo will see it");
				foreach(int width in new[] { 1000,500 }) {//the views beside the buttons, and among them
					controlReady.Size=new Size(width,controlReady.GetHeightNeeded(width));
					controlReady.PerformLayout();
					Control controlViews=Get<Control>(controlReady,"controlViews");
					Assert.IsTrue(controlViews.Bottom<=controlReady.Height,width.ToString());
					foreach(string name in new[] { "controlBeforeAfter","labelReady","labelTitle","labelDates","labelWho","butShare","checkTell","butLookCloser","butPutAway","labelMadeBy" }) {
						Assert.IsFalse(Get<Control>(controlReady,name).Bounds.IntersectsWith(controlViews.Bounds),name+" at "+width);
						Assert.IsTrue(Get<Control>(controlReady,name).Bottom<=controlReady.Height,name+" at "+width);
					}
				}
			});
		}

		///<summary>An image was cropped beside the open window: nothing goes out, and the new pictures are fetched.</summary>
		[TestMethod]
		public void AnImageChangedBesideTheWindow_IsShownAgain_NotShared() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FakeImageSharing fakeImageSharing=new FakeImageSharing();
				BeforeAfterModel beforeAfterModel=new BeforeAfterModel(FakeImageSharing.MakeData(FakeImageSharing.MakeComparison(0)),FakeImageSharing.AllRights,fakeImageSharing);
				List<string> listSaid=new List<string>();
				using FormBeforeAndAfter form=new FormBeforeAndAfter(beforeAfterModel,fakeImageSharing) { ActionSay=listSaid.Add };
				WindowBuilder.LoadWithoutShow(form,WindowBuilder.GetLayoutManager(form));
				form.FillAll();
				fakeImageSharing.HashSetChanged.Add(61);
				Press(form,"butMain");
				Assert.AreEqual(1,fakeImageSharing.CountRefused);
				Assert.AreEqual(ShareTexts.ImageChanged,listSaid.Single());
				Assert.AreEqual(2,fakeImageSharing.ListPictures.Count(x => x==61),"Fetched again, so that it is seen.");
				Press(form,"butMain");
				Assert.AreEqual(2,fakeImageSharing.ListSaves.Count);
				Assert.AreEqual(1,fakeImageSharing.CountRefused,"The new pictures were seen.");
			});
		}

		///<summary>Lined up anew by the person, after an image was cropped beside the window: the server would take this one, so its picture has to be the new one.</summary>
		[TestMethod]
		public void LinedUpAnew_AnImageThatWasChanged_IsFetchedAgain_AndTheOtherIsNot() {
			StaRunner.Run(() => {
				FakeImageSharing fakeImageSharing=new FakeImageSharing();
				using ComparisonPictures comparisonPictures=new ComparisonPictures(fakeImageSharing);
				Comparison comparison=FakeImageSharing.MakeComparison(0);
				comparisonPictures.Ask(comparison);
				comparisonPictures.Ask(comparison);
				Assert.IsTrue(comparisonPictures.HasBoth(comparison));
				CollectionAssert.AreEqual(new long[] { 58,61 },fakeImageSharing.ListPictures);
				fakeImageSharing.HashSetChanged.Add(61);
				Comparison comparisonNew=fakeImageSharing.LineUpAsync(912,58,61,Array.Empty<MarkedPlace>(),default).Result;
				Assert.IsFalse(comparisonPictures.HasBoth(comparisonNew),"Nothing is shared with the picture that was there before.");
				comparisonPictures.Ask(comparisonNew);
				Assert.IsTrue(comparisonPictures.HasBoth(comparisonNew));
				CollectionAssert.AreEqual(new long[] { 58,61,61 },fakeImageSharing.ListPictures);
			});
		}

		///<summary>Who closes the window while it is on its way does not go away in the belief that nothing was shared.</summary>
		[TestMethod]
		public void Closing_WhileItIsOnItsWay_SaysThatItWasShared() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FakeImageSharing fake=new FakeImageSharing { SaveWaiting=new TaskCompletionSource<bool>() };
				List<string> listSaid=new List<string>();
				using FormBeforeAndAfter form=new FormBeforeAndAfter(new BeforeAfterModel(FakeImageSharing.MakeData(FakeImageSharing.MakeComparison()),FakeImageSharing.AllRights,fake),fake) { ActionSay=listSaid.Add };
				WindowBuilder.LoadWithoutShow(form,WindowBuilder.GetLayoutManager(form));
				form.FillAll();
				Press(form,"butMain");
				FormClosingEventArgs formClosingEventArgs=new FormClosingEventArgs(CloseReason.UserClosing,false);
				form.GetType().GetMethod("OnFormClosing",FLAGS,new[] { typeof(FormClosingEventArgs) })!.Invoke(form,new object[] { formClosingEventArgs });
				Assert.IsTrue(formClosingEventArgs.Cancel);
				Assert.AreEqual(0,listSaid.Count);
				fake.SaveWaiting.SetResult(true);
				Pump(() => listSaid.Count>0);
				Assert.AreEqual(ShareTexts.SharedAlready,listSaid.Single());
				Assert.IsTrue(form.IsSaved);
				SharePatientModel sharePatientModel=new SharePatientModel(new SharePatient(912,"Ines Demo",47),new[] { new PortalReader(912,"Ines Demo",true,NoticeWay.Email) },
					Enumerable.Range(1,4).Select(x => new ImageToShare(60+x,0,"Smile")).ToArray(),fake);
				fake.SaveWaiting=new TaskCompletionSource<bool>();
				using FormShareWithPatient formShare=new FormShareWithPatient(sharePatientModel,fake) { ActionSay=listSaid.Add };
				WindowBuilder.LoadWithoutShow(formShare,WindowBuilder.GetLayoutManager(formShare));
				formShare.LoadPictures();
				Assert.AreEqual("Share all 4 with Ines Demo",Get<OpenPmsDental.UI.Button>(formShare,"butShare").Text);
				Press(formShare,"butShare");
				Press(formShare,"butCancel");
				fake.SaveWaiting.SetResult(true);
				Pump(() => listSaid.Count>1);
				Assert.AreEqual(ShareTexts.SharedAlready,listSaid[1]);
				Assert.AreEqual(DialogResult.OK,formShare.DialogResult,"The module reads its list again.");
			});
		}

		private static void Pump(Func<bool> funcIsDone) {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(5);
			while(!funcIsDone() && DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
		}

		///<summary>Who has Image Edit but may not share takes back a single image in the same window.</summary>
		[TestMethod]
		public void WhoMayNotShare_MayEndIt() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FakeImageSharing fake=new FakeImageSharing();
				SharePatientModel sharePatientModel=new SharePatientModel(new SharePatient(912,"Ines Demo",47),new[] { new PortalReader(912,"Ines Demo",true,NoticeWay.Email) },new[] { new ImageToShare(61,0,"Smile") },fake,
					new[] { new SharedImage { ShareNum=5,DocNum=61 } },new ShareRights(false,true,false));
				using FormShareWithPatient formShare=new FormShareWithPatient(sharePatientModel,fake);
				WindowBuilder.LoadWithoutShow(formShare,WindowBuilder.GetLayoutManager(formShare));
				formShare.LoadPictures();
				Assert.IsFalse(Get<OpenPmsDental.UI.Button>(formShare,"butShare").Enabled);
				StringAssert.Contains(Get<Label>(formShare,"labelStatus").Text,"Sharing needs the permission");
				object itemControls=((System.Collections.IEnumerable)Get<object>(formShare,"_listItemControls")).Cast<object>().Single();
				Assert.IsTrue(Get<OpenPmsDental.UI.Button>(itemControls,"ButStop").Enabled);
				formShare.GetType().GetMethod("StopSharing",FLAGS)!.Invoke(formShare,new[] { itemControls });
				Assert.AreEqual(ShareDo.Stop,fake.ListSaves.Single().listItems.Single().Do);
			});
		}
	}
}
