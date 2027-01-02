// The earlier photo over the camera's live picture: where it lies, how strong it is, and that neither a frozen picture nor anything else that is saved ever holds it. No camera and no database.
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
using ImagingCapture.Photo;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ImageShares;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;
using Task=System.Threading.Tasks.Task;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class EarlierPhotoTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		internal static Bitmap Fill(Color color,int width,int height) {
			Bitmap bitmap=new Bitmap(width,height);
			using Graphics g=Graphics.FromImage(bitmap);
			g.Clear(color);
			return bitmap;
		}

		[TestMethod]
		public void ItLiesWhereTheLivePictureDoes() {
			Assert.AreEqual(new Rectangle(0,50,400,200),EarlierPhotoOverlay.GetPlace(new Size(1600,800),new Rectangle(0,0,400,300)));
			Assert.AreEqual(new Rectangle(125,0,150,300),EarlierPhotoOverlay.GetPlace(new Size(400,800),new Rectangle(0,0,400,300)));
			Assert.AreEqual(Rectangle.Empty,EarlierPhotoOverlay.GetPlace(new Size(0,0),new Rectangle(0,0,400,300)));
		}

		[TestMethod]
		public void ItIsFaint_StrongerOrWeakerAsSet_AndGoneWhenOff() {
			using EarlierPhotoOverlay overlay=new EarlierPhotoOverlay();
			overlay.Set(new EarlierPhoto(Fill(Color.White,640,480),58,null));
			int Draw() {
				using Bitmap bitmap=Fill(Color.Black,400,300);
				using(Graphics g=Graphics.FromImage(bitmap)) {
					overlay.Paint(g,new Size(1280,960),new Rectangle(0,0,400,300));
				}
				return bitmap.GetPixel(200,150).R;
			}
			Assert.AreEqual(255*0.35,Draw(),2,"35 percent from the start");
			overlay.Percent=70;
			Assert.AreEqual(255*0.7,Draw(),2);
			overlay.Percent=0;
			Assert.AreEqual(EarlierPhotoOverlay.PercentMin,overlay.Percent,"On, it can always be seen.");
			overlay.IsOn=false;
			Assert.AreEqual(0,Draw());
			overlay.IsOn=true;
			overlay.Set(null);
			Assert.AreEqual(0,Draw());
		}

		internal sealed class FakeEarlierPhotos:IEarlierPhotos {
			public readonly List<long> ListAsked=new List<long>();
			public Dictionary<long,TaskCompletionSource<EarlierPhoto?>> DictionaryWaiting=new Dictionary<long,TaskCompletionSource<EarlierPhoto?>>();

			public Task<EarlierPhoto?> GetAsync(PhotoSlot? photoSlot,CancellationToken cancellationToken) {
				long num=photoSlot?.MountItemNum??0;
				ListAsked.Add(num);
				if(DictionaryWaiting.TryGetValue(num,out TaskCompletionSource<EarlierPhoto?>? waiting)) {
					return waiting.Task;
				}
				return Task.FromResult<EarlierPhoto?>(num==11 ? new EarlierPhoto(Fill(Color.White,640,480),58,new DateTime(2026,11,3)) : null);
			}
		}

		internal static T Get<T>(object target,string name) {
			return (T)target.GetType().GetField(name,FLAGS)!.GetValue(target)!;
		}

		///<summary>A session with a made-up mount of three slots, its first one next.</summary>
		internal static void RunSession(Action<ControlCameraSession,FakeEarlierPhotos> action) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				WindowsFormsSynchronizationContext.AutoInstall=false;//as in the program, where what follows an await comes back to the window's thread; else each DoEvents takes the context away
				SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
				CameraSessionGallery.GalleryStore galleryStore=new CameraSessionGallery.GalleryStore { PhotoMountState=new PhotoMountState { Mount=new Mount { MountNum=1,Description="Example",Width=900,Height=300 },
					ListSlots=new[] { 10,11,12 }.Select((x,i) => new PhotoSlot { MountItemNum=x,ItemOrder=i+1,Xpos=i*300,Width=300,Height=300,GuideLabel="View "+(i+1),SlotKind=MountSlotKind.Intraoral }).ToList() } };
				FakeEarlierPhotos fakeEarlierPhotos=new FakeEarlierPhotos();
				using ControlCameraSession controlCameraSession=new ControlCameraSession(galleryStore,x => x) { Size=new Size(1100,640),EarlierPhotos=fakeEarlierPhotos,FuncDisplayTeeth=x => x };
				Assert.AreEqual("",controlCameraSession.Start(new Patient { PatNum=912,LName="Demo",FName="Ines",Preferred="",MiddleI="" },galleryStore.PhotoMountState.Mount,5));
				action(controlCameraSession,fakeEarlierPhotos);
			});
		}

		internal static void SelectSlot(ControlCameraSession controlCameraSession,int idx) {
			controlCameraSession.Model.SelectSlot(idx);
			controlCameraSession.GetType().GetMethod("RefreshGuide",FLAGS)!.Invoke(controlCameraSession,null);
		}

		[TestMethod]
		public void EachViewAsksOnce_AndShowsItsOwnPhoto_OrNone() {
			RunSession((session,fake) => {
				CheckBoxShown(session,false);
				SelectSlot(session,1);
				Assert.IsNotNull(session.EarlierPhotoShown,"ended="+session.IsEnded+" asked="+string.Join(",",fake.ListAsked)+" next="+session.Model.IdxNext+" slot="+session.Model.SlotNext?.MountItemNum);
				Assert.AreEqual(58,session.EarlierPhotoShown!.DocNum);
				CheckBoxShown(session,true);
				SelectSlot(session,1);//drawn again
				CollectionAssert.AreEqual(new long[] { 10,11 },fake.ListAsked);
				SelectSlot(session,2);
				Assert.IsNull(session.EarlierPhotoShown);
				CheckBoxShown(session,false);
			});
		}

		private static void CheckBoxShown(ControlCameraSession session,bool isShown) {
			Assert.AreEqual(isShown,Get<bool>(session,"_isEarlierShown"));
		}

		[TestMethod]
		public void AnAnswerForAViewThatIsOver_ShowsNothing() {
			RunSession((session,fake) => {
				TaskCompletionSource<EarlierPhoto?> waiting=new TaskCompletionSource<EarlierPhoto?>();
				fake.DictionaryWaiting[11]=waiting;
				SelectSlot(session,1);
				SelectSlot(session,2);
				waiting.SetResult(new EarlierPhoto(Fill(Color.White,64,48),58,null));
				Application.DoEvents();
				Assert.IsNull(session.EarlierPhotoShown);
			});
		}

		[TestMethod]
		public void AFullMount_AsksForNothing() {
			RunSession((session,fake) => {
				SelectSlot(session,1);
				foreach(PhotoSlot photoSlot in session.Model.ListSlots) {
					photoSlot.IsFilled=true;
				}
				while(session.Model.SlotNext!=null) {
					session.Model.MarkSaved(session.Model.PlanShot());
				}
				session.GetType().GetMethod("RefreshGuide",FLAGS)!.Invoke(session,null);
				Assert.IsNull(session.EarlierPhotoShown);
				Assert.IsFalse(fake.ListAsked.Contains(0),"No earlier photo of no view.");
			});
		}

		#region Taken by itself
		///<summary>The same drawing as the camera would see it from a little beside: x and y in parts of the width.</summary>
		private static GrayPicture Look(double x,double y,double degrees,double zoom,float brightness=1) {
			using Bitmap bitmapSmile=FakeImageSharing.DrawSmile(false);
			using Bitmap bitmap=new Bitmap(800,600);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.TranslateTransform((float)(400+x*800),(float)(300+y*800));
				g.RotateTransform((float)degrees);
				g.ScaleTransform((float)zoom,(float)zoom);
				using System.Drawing.Imaging.ImageAttributes imageAttributes=new System.Drawing.Imaging.ImageAttributes();
				imageAttributes.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix { Matrix00=brightness,Matrix11=brightness,Matrix22=brightness*0.9f });
				g.DrawImage(bitmapSmile,new Rectangle(-400,-300,800,600),0,0,800,600,GraphicsUnit.Pixel,imageAttributes);
			}
			return GrayPicture.Make(bitmap,bitmap.Size);
		}

		[TestMethod]
		public void TheQuickLook_KnowsWhenTheTwoMeet_AlsoInOtherLight() {
			Assert.IsTrue(new LiveMatch(Look(0,0,0,1)).Look(Look(0,0,0,1)).IsMet);
			Assert.IsTrue(new LiveMatch(Look(0,0,0,1)).Look(Look(0.005,-0.005,0.5,1.01,0.6f)).IsMet,"nearly, and darker");
			LiveOffset beside=new LiveMatch(Look(0,0,0,1)).Look(Look(0.03,0.02,0,1));
			Assert.IsFalse(beside.IsMet,beside.X+" "+beside.Y);
			Assert.AreEqual("Nearly: move a little",beside.GetHint());
			foreach(int teeth in new[] { -2,-1,1,2 }) {//the teeth of the drawing are all alike: one beside the other fits well, but the lips don't
				LiveOffset oneBeside=new LiveMatch(Look(0,0,0,1)).Look(Look(teeth*0.072,0,0,1));
				Assert.IsFalse(oneBeside.IsMet,teeth+" teeth beside: "+oneBeside.X+", score "+oneBeside.Score);
			}
			LiveOffset small=new LiveMatch(Look(0,0,0,1)).Look(Look(0,0,0,0.88));
			Assert.IsFalse(small.IsMet);
			Assert.AreEqual("A little closer",small.GetHint());
			Assert.AreEqual("A little further away",new LiveMatch(Look(0,0,0,1)).Look(Look(0,0,0,1.14)).GetHint());
			using Bitmap bitmapXray=FakeImageSharing.DrawXray();
			Assert.IsFalse(new LiveMatch(Look(0,0,0,1)).Look(GrayPicture.Make(bitmapXray,bitmapXray.Size)).IsMet,"something else");
		}

		[TestMethod]
		public void TheHint_IsForWhatIsFurthestOff_EachByItsOwnLimit() {
			Assert.AreEqual("A little closer",new LiveOffset(0.03,0,1,1.07,0.8).GetHint(),"size 1.75, aside 1.5");
			Assert.AreEqual("A little further away",new LiveOffset(0,0,0,0.95,0.8).GetHint());
			Assert.AreEqual("Nearly: move a little",new LiveOffset(0,0.05,4,1.05,0.8).GetHint(),"aside 2.5, turn 2");
			Assert.AreEqual("Nearly: turn a little",new LiveOffset(0.03,0,5,1,0.8).GetHint());
			Assert.AreEqual("Bring the teeth onto the faint picture",new LiveOffset(0.05,0,0,1,0.29).GetHint());
			Assert.AreEqual("Bring the teeth onto the faint picture",new LiveOffset(0.01,0,1,1.01,0.44).GetHint(),"all within their limits, and not alike enough");
			Assert.AreEqual("Hold still...",new LiveOffset(0.01,0,1,1.01,0.46).GetHint());
		}

		///<summary>The same pictures and the same answers as in the other client of the API that has this table: near-pairs.json is from its tests (made-up mouths).</summary>
		[TestMethod]
		public void EveryClient_SaysTheSameOfTheSamePictures() {
			System.Text.Json.JsonElement json=System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(RepoPaths.Root(),"tests","UiRefreshTests","Data","near-pairs.json"))).RootElement;
			int width=json.GetProperty("width").GetInt32();
			int height=json.GetProperty("height").GetInt32();
			GrayPicture ToPicture(System.Text.Json.JsonElement element) {
				return new GrayPicture(element.GetBytesFromBase64().Select(x => x/255f).ToArray(),width,height);
			}
			Dictionary<string,string> dictionaryHints=new Dictionary<string,string> { ["closer"]="A little closer",["away"]="A little further away",["move"]="Nearly: move a little",["turn"]="Nearly: turn a little",
				["bring"]="Bring the teeth onto the faint picture",["hold"]=LiveOffset.HintStill };
			List<string> listWrong=new List<string>();
			foreach(System.Text.Json.JsonElement pair in json.GetProperty("pairs").EnumerateArray()) {
				LiveOffset liveOffset=new LiveMatch(ToPicture(json.GetProperty("earlier"))).Look(ToPicture(pair.GetProperty("live")));
				string text=pair.GetProperty("name").GetString()+": "+liveOffset.GetHint()+FormattableString.Invariant($" (x {liveOffset.X:0.000}, y {liveOffset.Y:0.000}, {liveOffset.Degrees:0.00} degrees, zoom {liveOffset.Zoom:0.000}, score {liveOffset.Score:0.000})");
				Console.WriteLine(text);
				if(liveOffset.GetHint()!=dictionaryHints[pair.GetProperty("says").GetString()!]) {
					listWrong.Add(text+", and the other client: "+pair.GetProperty("says").GetString()+" "+pair.GetProperty("found"));
				}
			}
			foreach(System.Text.Json.JsonElement rule in json.GetProperty("rule").EnumerateArray()) {
				System.Text.Json.JsonElement found=rule.GetProperty("found");
				LiveOffset liveOffset=new LiveOffset(found.GetProperty("x").GetDouble(),found.GetProperty("y").GetDouble(),found.GetProperty("deg").GetDouble(),found.GetProperty("zoom").GetDouble(),found.GetProperty("score").GetDouble());
				if(liveOffset.GetHint()!=dictionaryHints[rule.GetProperty("says").GetString()!]) {
					listWrong.Add("The rule alone: "+found+" gives "+liveOffset.GetHint());
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		[TestMethod]
		public void AStillHand_IsKnownFromTheLookBefore() {
			LiveMatch liveMatch=new LiveMatch(Look(0,0,0,1));
			liveMatch.Look(Look(0,0,0,1));
			Assert.IsFalse(liveMatch.IsStill,"nothing to compare with yet");
			liveMatch.Look(Look(0.002,0,0,1));
			Assert.IsTrue(liveMatch.IsStill);
			liveMatch.Look(Look(0.06,0,0,1));
			Assert.IsFalse(liveMatch.IsStill);
		}

		///<summary>A session that holds a photo of its second view, as if it had taken it by itself; what it keeps meanwhile lies in a folder of this test.</summary>
		internal static void RunHeld(Action<ControlCameraSession,CameraSessionGallery.GalleryStore,string> action) {
			string folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),"held-photo-"+Guid.NewGuid().ToString("N"));
			System.IO.Directory.CreateDirectory(folder);
			try {
				RunSession((session,fake) => {
					session.FolderHeld=folder;
					SelectSlot(session,1);
					using Bitmap bitmap=Fill(Color.White,64,48);
					Assert.AreEqual(true,Call(session,"Hold",bitmap,session.Model.PlanShot()));
					action(session,Get<CameraSessionGallery.GalleryStore>(session,"_store"),folder);
				});
			}
			finally {
				System.IO.Directory.Delete(folder,true);
			}
		}

		internal static object? Call(object target,string name,params object[] arguments) {
			return target.GetType().GetMethod(name,FLAGS)!.Invoke(target,arguments);
		}

		///<summary>Until every photo of the session is in the chart or kept: behind the screen, so its messages have to run here.</summary>
		internal static void WaitFiled(ControlCameraSession session,int seconds=20) {
			PhotoFiling photoFiling=Get<PhotoFiling>(session,"_photoFiling");
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(seconds);
			while(photoFiling.Count>0 && DateTime.Now<dateTimeEnd) {
				Application.DoEvents();
				Thread.Sleep(5);
			}
			Assert.AreEqual(0,photoFiling.Count);
		}

		internal static int CountFiles(string folder) {
			return System.IO.Directory.GetFiles(folder).Length;
		}

		[TestMethod]
		public void Again_LeavesNothing_AndTheSameViewIsNext() {
			RunHeld((session,store,folder) => {
				Assert.AreEqual(0,session.Model.ListShots.Count,"Nothing is filed while it shows.");
				Assert.AreEqual(2,CountFiles(folder),"But it is kept, should the program stop.");
				Assert.AreEqual(false,Call(session,"IsToLook"),"Nothing is taken while it shows.");
				Assert.IsTrue(Get<System.Windows.Forms.Timer>(session,"timerShown").Enabled,"Who does nothing goes on.");
				Call(session,"EndHeld",true);
				Assert.AreEqual(0,session.Model.ListShots.Count);
				Assert.AreEqual(0,store.CountImported,"And no right was asked for: nobody is signed in here.");
				Assert.AreEqual(0,CountFiles(folder));
				Assert.AreEqual(1,session.Model.IdxNext);
				Assert.AreEqual(false,Call(session,"IsToLook"),"Or the same photo would come back at once.");
				session.GetType().GetField("_dateTimeNotBefore",FLAGS)!.SetValue(session,DateTime.Now);
				Assert.AreEqual(true,Call(session,"IsToLook"),"Two seconds later it may be taken again.");
			});
		}

		[TestMethod]
		public void Next_OrLeavingTheCamera_FilesIt() {
			RunHeld((session,store,folder) => {
				Call(session,"EndHeld",false);
				WaitFiled(session);
				Assert.AreEqual(1,store.CountImported);
				Assert.AreEqual(1,session.Model.ListShots.Count);
				Assert.AreEqual(0,CountFiles(folder));
				Assert.IsFalse(Get<System.Windows.Forms.Timer>(session,"timerShown").Enabled);
			});
			RunHeld((session,store,folder) => {
				session.End();
				WaitFiled(session);
				Assert.AreEqual(1,store.CountImported,"Nobody said Again.");
				Assert.AreEqual(0,CountFiles(folder));
			});
		}

		///<summary>Taken again after Next: the new one is in its place, the one before stays in the chart, and a line says so. Nothing is deleted: the store here refuses to.</summary>
		[TestMethod]
		public void TakenAgainAfterNext_TheNewOneIsShown_AndTheOneBeforeStays() {
			foreach(bool isMount in new[] { true,false }) {
				RunHeld((session,store,folder) => {
					Call(session,"EndHeld",false);
					WaitFiled(session);
					PhotoShot photoShot=session.Model.ListShots.Single();
					if(isMount) {//moving it beside the mount's slots needs the rights of a retake: what is left of it here
						Get<HashSet<int>>(session,"_hashSetRetaken").Add(photoShot.IdxSlot);
						session.Model.RemoveShot(photoShot);
					}
					else {
						session.GetType().GetField("_mount",FLAGS)!.SetValue(session,null);
						Call(session,"Retake",photoShot);
						Assert.AreEqual(false,Call(session,"IsToLook"),"The same photo would come back at once.");
						Assert.AreEqual(0,session.Model.ListShots.Count);
					}
					SelectSlot(session,1);
					using Bitmap bitmap=Fill(Color.White,64,48);
					Assert.AreEqual(true,Call(session,"Hold",bitmap,session.Model.PlanShot()));
					Call(session,"EndHeld",false);
					WaitFiled(session);
					Assert.AreEqual(902,session.Model.ListShots.Single().DocNum,"The new one.");
					Assert.AreEqual(isMount ? "The new photo is in the mount; the one before is kept in the chart." : "The new photo is taken; the one before is kept in the chart.",
						Get<Control>(session,"labelInfo").Text);
				});
			}
		}

		///<summary>A press in the same moment was meant for this photo: another one would be the same view in the next place. Later it says Next.</summary>
		[TestMethod]
		public void APress_WhileThePhotoShows_TakesNoSecondOne() {
			RunHeld((session,store,folder) => {
				session.RequestCapture(ImagingCapture.Video.CaptureRequestSource.Trigger,null);
				Assert.AreEqual(0,store.CountImported,"On its way when the photo was taken by itself: it still shows.");
				Assert.IsNotNull(Get<object?>(session,"_heldPhoto"));
				session.GetType().GetField("_dateTimeHeld",FLAGS)!.SetValue(session,DateTime.Now.AddSeconds(-2));
				session.RequestCapture(ImagingCapture.Video.CaptureRequestSource.Trigger,null);
				WaitFiled(session);
				Assert.AreEqual(1,store.CountImported);
				Assert.AreEqual(1,session.Model.ListShots.Count);
				Assert.AreEqual(2,session.Model.IdxNext);
			});
		}

		[TestMethod]
		public void Teeth_ChosenWhileThePhotoShows_AreItsTeeth() {
			RunHeld((session,store,folder) => {
				session.FuncPickTeeth=(toothNumbers,toothNumbersSlot) => {
					Assert.IsFalse(Get<System.Windows.Forms.Timer>(session,"timerShown").Enabled,"It waits for the teeth.");
					Assert.AreEqual(0,PhotoQuarantine.List(folder).Count,"And nothing else files it.");
					return "8,9";
				};
				Call(session,"PickTeethNext");
				Assert.AreEqual("8,9",Get<PhotoShotPlan>(Get<object>(session,"_heldPhoto"),"Plan").ToothNumbers);
				Assert.IsTrue(Get<System.Windows.Forms.Timer>(session,"timerShown").Enabled);
				Call(session,"EndHeld",false);
				WaitFiled(session);
				Assert.AreEqual("8,9",store.DocumentUpdated.ToothNumbers);
				Assert.AreNotEqual("8,9",session.Model.GetTeethNext());
			});
		}

		///<summary>Ctrl+Z means the photo that shows, and Right means Next.</summary>
		[TestMethod]
		public void CtrlZ_IsAgain_AndRightIsNext_WhileThePhotoShows() {
			RunHeld((session,store,folder) => {
				Call(session,"RetakeLast");
				Assert.AreEqual(0,store.CountImported);
				Assert.AreEqual(0,CountFiles(folder));
				Assert.AreEqual(1,session.Model.IdxNext);
			});
			RunHeld((session,store,folder) => {
				Call(session,"Skip",true);
				WaitFiled(session);
				Assert.AreEqual(1,store.CountImported);
				Assert.AreEqual(2,session.Model.IdxNext,"One view on, not two.");
			});
		}

		///<summary>A virus scanner has the file open: it is not filed for that, and goes when it can.</summary>
		[TestMethod]
		public void Again_HoldsAlsoWhenTheFileIsInUse() {
			RunHeld((session,store,folder) => {
				string path=Get<PhotoUnsaved>(Get<object>(session,"_heldPhoto"),"PhotoUnsaved").PathImage;
				using(System.IO.FileStream fileStream=new System.IO.FileStream(path,System.IO.FileMode.Open,System.IO.FileAccess.Read,System.IO.FileShare.Read)) {
					Call(session,"EndHeld",true);
					Assert.AreEqual(2,CountFiles(folder));
					Assert.AreEqual(0,PhotoQuarantine.List(folder).Count);
				}
				Assert.AreEqual(0,PhotoQuarantine.List(folder).Count);
				Assert.AreEqual(0,CountFiles(folder));
			});
		}

		[TestMethod]
		public void HeldPhoto_ThatCannotBeFiled_IsKept() {
			RunHeld((session,store,folder) => {
				store.IsImportFailing=true;
				Call(session,"EndHeld",false);
				WaitFiled(session);
				Assert.AreEqual(0,session.Model.ListShots.Count);
				PhotoUnsaved photoUnsaved=PhotoQuarantine.List(folder).Single();
				Assert.IsFalse(photoUnsaved.IsWaiting,"A person files it, from the unsaved photos.");
			});
		}

		[TestMethod]
		public void HeldPhoto_IsNobodyElses_UntilItsTimeIsOver() {
			RunHeld((session,store,folder) => {
				Assert.AreEqual(0,PhotoQuarantine.List(folder).Count,"The session still shows it: nothing else files it.");
				PhotoUnsaved photoUnsaved=Get<PhotoUnsaved>(Get<object>(session,"_heldPhoto"),"PhotoUnsaved");
				photoUnsaved.DateTimeHeldUntil=DateTime.Now.AddMinutes(-1);//the program stopped in between, and was started again
				Assert.IsTrue(PhotoQuarantine.Rewrite(photoUnsaved));
				PhotoUnsaved photoUnsavedFound=PhotoQuarantine.List(folder).Single();
				Assert.IsTrue(photoUnsavedFound.IsWaiting,"It is filed by itself.");
				Assert.AreEqual(photoUnsaved.CaptureKey,photoUnsavedFound.CaptureKey,"And once, whatever was sent before.");
				Assert.AreEqual(11L,photoUnsavedFound.MountItemNum);
			});
		}

		[TestMethod]
		public void TakenOnce_AfterSeveralLooksInARow_NotInPassing() {
			RunSession((session,fake) => {
				SelectSlot(session,1);
				MethodInfo methodInfo=session.GetType().GetMethod("TakeLook",FLAGS)!;
				bool isStill=true;
				LiveOffset met=new LiveOffset(0,0,0,1,0.9);
				Assert.IsTrue(met.IsMet);
				void TakeLook(LiveOffset liveOffset) {
					methodInfo.Invoke(session,new object[] { liveOffset,isStill });
				}
				TakeLook(met);
				TakeLook(met);
				TakeLook(new LiveOffset(0.05,0,0,1,0.9));
				TakeLook(met);
				TakeLook(met);
				isStill=false;
				TakeLook(met);
				StringAssert.Contains(Get<Label>(session,"labelGuide").Text,"Hold still");
				Assert.IsFalse(Get<bool>(session,"_isGoodShown"),"The hand moved: the count begins anew.");
				isStill=true;
				TakeLook(met);
				TakeLook(met);
				Assert.IsFalse(Get<bool>(session,"_isTakenByItself"),"It only passed by.");
				Assert.IsTrue(Get<bool>(session,"_isGoodShown"),"the green edge");
				TakeLook(met);
				Assert.IsTrue(Get<bool>(session,"_isTakenByItself"));
				MethodInfo methodInfoIsToLook=session.GetType().GetMethod("IsToLook",FLAGS)!;
				Assert.AreEqual(false,methodInfoIsToLook.Invoke(session,null),"Once for each view.");
				SelectSlot(session,2);
				SelectSlot(session,1);
				Assert.AreEqual(true,methodInfoIsToLook.Invoke(session,null));
				Get<OpenPmsDental.UI.CheckBox>(session,"checkEarlier").Checked=false;
				Assert.AreEqual(true,methodInfoIsToLook.Invoke(session,null),"Hidden, it is compared all the same.");
			});
		}
		#endregion

		[TestMethod]
		public void WhatIsFrozen_AndTheLivePictureItself_NeverHoldIt() {
			RunSession((session,fake) => {
				SelectSlot(session,1);
				PictureBox pictureLive=Get<PictureBox>(session,"pictureLive");
				pictureLive.Image=Fill(Color.Black,640,480);
				using Bitmap bitmapScreen=new Bitmap(pictureLive.Width,pictureLive.Height);
				pictureLive.DrawToBitmap(bitmapScreen,pictureLive.ClientRectangle);
				Assert.IsTrue(bitmapScreen.GetPixel(bitmapScreen.Width/2,bitmapScreen.Height/2).R>70,"It is on the screen.");
				using Bitmap bitmapCopied=new Bitmap(pictureLive.Image);//what Freeze copies and Capture saves
				Assert.AreEqual(0,bitmapCopied.GetPixel(320,240).R);
				session.GetType().GetField("_bitmapFrozen",FLAGS)!.SetValue(session,Fill(Color.Black,640,480));
				using Bitmap bitmapFrozen=new Bitmap(pictureLive.Width,pictureLive.Height);
				pictureLive.DrawToBitmap(bitmapFrozen,pictureLive.ClientRectangle);
				Assert.IsTrue(bitmapFrozen.GetPixel(bitmapFrozen.Width/2,bitmapFrozen.Height/2).R<30,"A frozen picture shows what will be saved.");
			});
		}
	}
}
