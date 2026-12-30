// READS-SETUP (docs/port-notes/READS-SETUP.md): Edit Badge ID of Setup, Security Badges, where the number of a badge is not told: its box is empty also for a user who has a badge. At 100% and 150%, drawn off screen; no
// database. Opt-in: OPMS_BADGE_WINDOW_GALLERY names the folder; badge-<before|after>-<100|150>.png. Its question is in UiRefreshTests, NewMessagesGallery. Fictional user and number.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class BadgeWindowGallery {
		[TestMethod]
		public void Gallery_BadgeWindow_At100And150() {
			string folder=Environment.GetEnvironmentVariable("OPMS_BADGE_WINDOW_GALLERY")??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: OPMS_BADGE_WINDOW_GALLERY names the folder for the pictures.");
			}
			Directory.CreateDirectory(folder);
			WpfGalleryKit.RunSta(() => {
				if(!WpfGalleryKit.RendersWpf()) {
					throw new AssertInconclusiveException("WPF draws nothing in this session (a disconnected or locked desktop): run the gallery on a connected desktop.");
				}
				foreach(bool isNumberTold in new[] { true,false }) {
					foreach(float scale in new[] { 1f,1.5f }) {
						Userod userod=new Userod { UserNum=20,UserName="Sam",BadgeId="4720" };
						if(!isNumberTold) {
							userod.BadgeId="";
							typeof(TableBase).GetMethod("SetColumnsNotKnown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(userod,new object[] { new[] { nameof(Userod.BadgeId) } });
						}
						FrmBadgeEdit frmBadgeEdit=new FrmBadgeEdit { UserodCur=userod };
						WpfGalleryKit.RaiseLoad(frmBadgeEdit);
						WpfGalleryKit.Render(frmBadgeEdit,Path.Combine(folder,"badge-"+(isNumberTold ? "before-" : "after-")+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
			Assert.AreEqual(4,Directory.GetFiles(folder,"badge-*.png").Length);
		}
	}
}
