// CRM-1 (docs/specs/crm.md, 11.2; docs/specs/ui-organization.md #10): the count of the main toolbar's Inbox is seen. It was in the button's
// NotificationText, which the toolbar draws for drop-down buttons alone; it is in the button's text now, as Dictations' is. The guard: no button that is
// not a drop-down is given a NotificationText. Opt-in, OPMS_CRMINBOX_GALLERY: the main toolbar before and after, at 100% and 150%. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using UiRefreshTests.Scan;
using UiRefreshTests.Toolbars;
using UiRefreshTests.UiEntryPoints;

namespace UiRefreshTests {
	[TestClass]
	public class CrmInboxCountTests {
		///<summary>The button alone on a toolbar.</summary>
		private static Bitmap Draw(ODToolBarButton odToolBarButton) {
			using ToolBarOD toolBarOD=new ToolBarOD { Size=new Size(200,25) };
			toolBarOD.Buttons.Add(odToolBarButton);
			return ToolBarPictureTests.Draw(toolBarOD);
		}

		private static bool IsSame(Bitmap bitmap,Bitmap bitmapOther) {
			for(int x=0;x<bitmap.Width;x++) {
				for(int y=0;y<bitmap.Height;y++) {
					if(bitmap.GetPixel(x,y)!=bitmapOther.GetPixel(x,y)) {
						return false;
					}
				}
			}
			return true;
		}

		[TestMethod]
		public void Inbox_ShowsItsCount() {
			StaRunnerHelpers.RunSta(() => {
				NoDatabaseGuard.Install();
				Assert.AreEqual("Inbox",FormOpenDental.MakeCrmInboxButton("","").Text);
				Assert.AreEqual("Inbox (3)",FormOpenDental.MakeCrmInboxButton("3","").Text);
				Assert.AreEqual("Inbox (99+)",FormOpenDental.MakeCrmInboxButton("99+","").Text);
				Assert.AreEqual("The follow-up inbox; read at 3:00 PM.",FormOpenDental.MakeCrmInboxButton("3","The follow-up inbox; read at 3:00 PM.").ToolTipText);
				using Bitmap bitmapNone=Draw(FormOpenDental.MakeCrmInboxButton("",""));
				using Bitmap bitmapThree=Draw(FormOpenDental.MakeCrmInboxButton("3",""));
				using Bitmap bitmapFour=Draw(FormOpenDental.MakeCrmInboxButton("4",""));
				Assert.IsFalse(IsSame(bitmapNone,bitmapThree),"The count is on the screen.");
				Assert.IsFalse(IsSame(bitmapThree,bitmapFour));
				ODToolBarButton odToolBarButtonBefore=FormOpenDental.MakeCrmInboxButton("","");
				odToolBarButtonBefore.NotificationText="3";
				using Bitmap bitmapBefore=Draw(odToolBarButtonBefore);
				Assert.IsTrue(IsSame(bitmapNone,bitmapBefore),"What the guard below is for: a plain button's NotificationText is not drawn.");
			});
		}

		///<summary>Every button of the program that is given a NotificationText is a drop-down.</summary>
		[TestMethod]
		public void NotificationText_IsOnlyOnDropDowns() {
			List<string> listProblems=new List<string>();
			int count=0;
			foreach(string path in Directory.GetFiles(Path.Combine(RepoPaths.Root(),"OpenPmsDental"),"*.cs",SearchOption.AllDirectories)) {
				string text=ToolBarSources.RemoveComments(File.ReadAllText(path));
				foreach(string name in Regex.Matches(text,@"(\w+)\.NotificationText\s*=[^=]").Select(x => x.Groups[1].Value).Distinct()) {
					count++;
					if(!Regex.IsMatch(text,Regex.Escape(name)+@"\.Style\s*=\s*ODToolBarButtonStyle\.DropDownButton")) {
						listProblems.Add(Path.GetFileName(path)+": "+name);
					}
				}
			}
			Assert.IsTrue(count>=2,"Tasks and eRx have one.");
			Assert.AreEqual(0,listProblems.Count,"The toolbar does not draw this; put the count in the button's text: "+string.Join(", ",listProblems));
		}

		[TestMethod]
		public void Gallery_MainToolbar_BeforeAndAfter() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_CRMINBOX_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_CRMINBOX_GALLERY names the folder.");
			}
			StaRunnerHelpers.RunSta(() => {
				NoDatabaseGuard.Install();
				List<string> listToolBar=UiEntryPointTests.ReadMainToolBar(RepoPaths.Root());
				foreach(bool isAfter in new[] { false,true }) {
					string folderSide=Path.Combine(folder,isAfter ? "after" : "before");
					Directory.CreateDirectory(folderSide);
					foreach(float scale in new[] { 1f,1.5f }) {
						using Bitmap bitmap=UiOrgGallery.DrawToolBar(listToolBar,scale,isInboxCountInText:isAfter);
						bitmap.Save(Path.Combine(folderSide,"main-toolbar-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
					}
				}
			});
		}
	}
}
