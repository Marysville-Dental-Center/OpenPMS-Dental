// READS-S3 (docs/port-notes/READS-S3.md): the text that stands in the place of a module's content. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ScreenNoticeTests {
		///<summary>Windows makes a point larger on a monitor at 150%. Made larger by the program as well, the text was 1.5 times as large as everything around it.</summary>
		[TestMethod]
		public void TheText_IsNotScaledTwice_OnALargerMonitor() {
			StaRunner.Run(() => {
				int height100=GetTextHeight(1f);
				Assert.IsTrue(height100>4,"There is a text.");
				Assert.AreEqual(height100,GetTextHeight(1.5f),"The bitmap has 96 dpi both times, so the points give the same height.");
			},TimeSpan.FromMinutes(1));
		}

		///<summary>From the first row of the picture with ink to the last.</summary>
		private static int GetTextHeight(float scale) {
			LayoutManagerForms layoutManager=new LayoutManagerForms { IsZoomOff=true };
			layoutManager.SetScaleMS(scale);
			using Bitmap bitmap=new Bitmap(400,200);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				ScreenNoticePanel.Draw(g,bitmap.Size,"Loading...",layoutManager);
			}
			int colorBack=bitmap.GetPixel(0,0).ToArgb();
			int first=-1;
			int last=-1;
			for(int y=0;y<bitmap.Height;y++) {
				for(int x=0;x<bitmap.Width;x++) {
					if(bitmap.GetPixel(x,y).ToArgb()!=colorBack) {
						first=first<0 ? y : first;
						last=y;
						break;
					}
				}
			}
			return first<0 ? 0 : last-first+1;
		}
	}
}
