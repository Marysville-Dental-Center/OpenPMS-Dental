// IMG-CAMBUTTON (docs/specs/imaging-camera-button.md): what a plain Camera click starts, decided without a window or a database, and the
// setting's stored form and log text. The layouts are made-up numbers and names.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using ImagingCapture.Photo;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingCapture.Tests {
	[TestClass]
	public class CameraButtonDecisionTests {
		private static readonly List<long> _listLayouts=new List<long> { 21,34,55 };

		private static CameraButtonStart Decide(CameraButtonChoice choice,long last,bool isSelectedUnfinished=false,List<long> listLayouts=null) {
			return CameraButtonDecision.Decide(choice,last,listLayouts??_listLayouts,isSelectedUnfinished);
		}

		private static void AssertStart(CameraButtonStart start,CameraButtonStartKind kind,long mountDefNum=0,bool isFallback=false) {
			Assert.AreEqual(kind,start.Kind);
			Assert.AreEqual(mountDefNum,start.MountDefNum);
			Assert.AreEqual(isFallback,start.IsFallback);
		}

		[TestMethod]
		public void QuickPhotos_TheDefault_StartsQuickPhotos_WhateverWasLast() {
			foreach(long last in new long[] { -1,0,34 }) {
				AssertStart(Decide(CameraButtonChoice.Default,last),CameraButtonStartKind.QuickPhotos);
				AssertStart(Decide(null,last),CameraButtonStartKind.QuickPhotos);
			}
			Assert.AreEqual(CameraButtonOpens.QuickPhotos,CameraButtonChoice.Default.Opens);
		}

		[TestMethod]
		public void LastSession_AsTheButtonWasBefore() {
			CameraButtonChoice choice=new CameraButtonChoice(CameraButtonOpens.LastSession);
			AssertStart(Decide(choice,0),CameraButtonStartKind.QuickPhotos);
			AssertStart(Decide(choice,34),CameraButtonStartKind.NewPhotoMount,34);
			AssertStart(Decide(choice,-1),CameraButtonStartKind.NewPhotoMount,21);//none started yet: the first photo layout
			AssertStart(Decide(choice,99),CameraButtonStartKind.NewPhotoMount,21);//the last layout is gone: the first one
			AssertStart(Decide(choice,-1,listLayouts:new List<long>()),CameraButtonStartKind.QuickPhotos);//no photo layout at all
			AssertStart(Decide(choice,34,listLayouts:new List<long>()),CameraButtonStartKind.QuickPhotos);
		}

		[TestMethod]
		public void PhotoMount_StartsThatLayout_OrQuickPhotosWhenItIsGone() {
			AssertStart(Decide(new CameraButtonChoice(CameraButtonOpens.PhotoMount,55),0),CameraButtonStartKind.NewPhotoMount,55);
			AssertStart(Decide(new CameraButtonChoice(CameraButtonOpens.PhotoMount,55),34),CameraButtonStartKind.NewPhotoMount,55);
			AssertStart(Decide(new CameraButtonChoice(CameraButtonOpens.PhotoMount,77),34),CameraButtonStartKind.QuickPhotos,isFallback:true);
			AssertStart(Decide(new CameraButtonChoice(CameraButtonOpens.PhotoMount,0),34),CameraButtonStartKind.QuickPhotos,isFallback:true);
			AssertStart(Decide(new CameraButtonChoice(CameraButtonOpens.PhotoMount,55),0,listLayouts:new List<long>()),CameraButtonStartKind.QuickPhotos,
				isFallback:true);
		}

		[TestMethod]
		public void SelectedUnfinishedPhotoMountOfToday_IsContinued_WhateverTheSetting() {
			foreach(CameraButtonChoice choice in new[] { CameraButtonChoice.Default,new CameraButtonChoice(CameraButtonOpens.LastSession),
				new CameraButtonChoice(CameraButtonOpens.PhotoMount,55),new CameraButtonChoice(CameraButtonOpens.PhotoMount,77) })
			{
				AssertStart(Decide(choice,34,isSelectedUnfinished:true),CameraButtonStartKind.ContinueSelected);
			}
		}

		[TestMethod]
		public void StoredForm_Invariant_UnknownValuesReadAsQuickPhotos() {
			Assert.AreEqual("QuickPhotos",CameraButtonSetting.Format(CameraButtonChoice.Default));
			Assert.AreEqual("LastSession",CameraButtonSetting.Format(new CameraButtonChoice(CameraButtonOpens.LastSession)));
			Assert.AreEqual("MountDef:1234567",CameraButtonSetting.Format(new CameraButtonChoice(CameraButtonOpens.PhotoMount,1234567)));
			Assert.AreEqual("QuickPhotos",CameraButtonSetting.Format(new CameraButtonChoice(CameraButtonOpens.PhotoMount,0)),"No layout: Quick photos.");
			Assert.AreEqual(new CameraButtonChoice(CameraButtonOpens.LastSession),CameraButtonSetting.Parse("LastSession"));
			Assert.AreEqual(new CameraButtonChoice(CameraButtonOpens.LastSession),CameraButtonSetting.Parse(" LastSession "));
			Assert.AreEqual(new CameraButtonChoice(CameraButtonOpens.PhotoMount,12),CameraButtonSetting.Parse("MountDef:12"));
			foreach(string value in new[] { null,"","QuickPhotos","lastsession","MountDef:","MountDef:0","MountDef:-3","MountDef:1.5","MountDef: 12",
				"MountDef:99999999999999999999","Video" })
			{
				Assert.AreEqual(CameraButtonChoice.Default,CameraButtonSetting.Parse(value),"'"+value+"' reads as the default.");
			}
			Assert.AreEqual(0,new CameraButtonChoice(CameraButtonOpens.LastSession,12).MountDefNum,"Only a photo mount choice keeps a layout.");
		}

		[TestMethod]
		public void LogText_NamesTheOldAndNewChoice() {
			System.Func<long,string> funcName=x => x==12 ? "Intraoral 5" : null;
			Assert.AreEqual("Camera button opens changed from Quick photos to The last session used",
				CameraButtonSetting.GetLogText(CameraButtonChoice.Default,new CameraButtonChoice(CameraButtonOpens.LastSession),funcName));
			Assert.AreEqual("Camera button opens changed from The last session used to the photo mount layout \"Intraoral 5\" (MountDefNum 12)",
				CameraButtonSetting.GetLogText(new CameraButtonChoice(CameraButtonOpens.LastSession),new CameraButtonChoice(CameraButtonOpens.PhotoMount,12),
				funcName));
			Assert.AreEqual("Camera button opens changed from the photo mount layout MountDefNum 13 to Quick photos",
				CameraButtonSetting.GetLogText(new CameraButtonChoice(CameraButtonOpens.PhotoMount,13),CameraButtonChoice.Default,funcName));
			Assert.AreEqual("Camera button opens changed from the photo mount layout MountDefNum 13 to Quick photos",
				CameraButtonSetting.GetLogText(new CameraButtonChoice(CameraButtonOpens.PhotoMount,13),CameraButtonChoice.Default,null));
		}
	}
}
