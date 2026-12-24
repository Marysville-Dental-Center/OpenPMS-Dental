// SURF-CHOSEN (docs/specs/surface-buttons-chosen.md; owner, 2026-12-23: "Accent tint"): a chosen surface button of the Chart's Enter Treatment and
// of Edit Procedure draws in the accent tint. Since UI-4a the program's button ignored the white background the surface code set, so a chosen
// surface looked like the others. The look, the button's IsChosen, and the surface code keeping its state there rather than in BackColor.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class SurfaceButtonChosenTests {
		[TestMethod]
		public void DrawButtonChosen_IsTheAccentTint_WithAnAccentEdge() {
			using Bitmap bitmap=new Bitmap(40,24,PixelFormat.Format24bppRgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.Black);
				EnumUiColor uiColorText=UiControlPaint.DrawButtonChosen(g,new Rectangle(0,0,40,24),false,1f);
				Assert.AreEqual(EnumUiColor.TextSelected,uiColorText);
			}
			AssertColour(UiTheme.GetColor(EnumUiColor.AccentSubtle),bitmap.GetPixel(8,6),"the fill");
			AssertColour(UiTheme.GetColor(EnumUiColor.Accent),bitmap.GetPixel(20,0),"the edge");
		}

		[TestMethod]
		public void Button_Chosen_DrawsTheTint_AndNotChosen_DrawsAsBefore() {
			StaRunner.Run(() => {
				foreach(bool isChosen in new[] { true,false }) {
					using OpenPmsDental.UI.Button button=new OpenPmsDental.UI.Button { Bounds=new Rectangle(0,0,30,20),Text="" };
					button.IsChosen=isChosen;
					using Bitmap bitmap=new Bitmap(30,20,PixelFormat.Format24bppRgb);
					button.DrawToBitmap(bitmap,new Rectangle(0,0,30,20));
					Color colorExpected=UiTheme.GetColor(isChosen ? EnumUiColor.AccentSubtle : EnumUiColor.SurfaceRaised);
					AssertColour(colorExpected,bitmap.GetPixel(15,10),isChosen ? "a chosen button" : "a button not chosen");
				}
			});
		}

		[TestMethod]
		public void Button_IsChosen_IsFalseByDefault_AndNotInTheDesigner() {
			using OpenPmsDental.UI.Button button=new OpenPmsDental.UI.Button();
			Assert.IsFalse(button.IsChosen);
			System.ComponentModel.PropertyDescriptor? propertyDescriptor=System.ComponentModel.TypeDescriptor.GetProperties(button)["IsChosen"];
			Assert.IsNotNull(propertyDescriptor);
			Assert.IsFalse(propertyDescriptor!.IsBrowsable);
		}

		[TestMethod]
		public void SurfaceCode_KeepsTheStateInIsChosen_NotInBackColor() {
			foreach(string relative in new[] { @"OpenPmsDental\Main Modules\ControlChart.cs",@"OpenPmsDental\Forms\FormProcEdit.cs" }) {
				string text=File.ReadAllText(Path.Combine(RepoRoot(),relative));
				MatchCollection matchCollection=Regex.Matches(text,@"\bbut(?:M|OI|L|L5|V|BF|D)\.BackColor\b");
				Assert.AreEqual(0,matchCollection.Count,relative+": a surface button's BackColor, which the button does not draw");
				StringAssert.Contains(text,"butL5.IsChosen",relative);
			}
		}

		private static void AssertColour(Color colorExpected,Color colorActual,string what) {
			Assert.AreEqual(colorExpected.ToArgb() & 0xFFFFFF,colorActual.ToArgb() & 0xFFFFFF,what+": expected "+colorExpected.Name+", found "+colorActual.Name);
		}

		private static string RepoRoot() {
			string? dir=AppContext.BaseDirectory;
			while(dir!=null && !File.Exists(Path.Combine(dir,"OpenDental.sln"))) {
				dir=Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
			}
			Assert.IsNotNull(dir,"the repository root above "+AppContext.BaseDirectory);
			return dir!;
		}
	}
}
