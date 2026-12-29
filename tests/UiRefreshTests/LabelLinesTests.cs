// LABEL-LINES (docs/port-notes/SCALED-SCREEN.md): a line of text is a whole number of pixels, 15 at 100% and 20 at 125%, where a window plans 18.75. A label of several lines gets what it lacks from the free room under it
// (LayoutManagerForms.GrowLabelsOfSeveralLines). Every window of the program, laid out at 125% and 150%: a text that shows all its lines at 100% shows them there too. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class LabelLinesTests {
		private const TextFormatFlags FLAGS=TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl;

		///<summary>"1" writes label-lines.tsv again, after a window was corrected.</summary>
		private const string VARIABLE_WRITE="OPMS_UI_LABEL_LINES_WRITE";

		[TestMethod]
		public void ALabelOfSeveralLines_LosesNone_AtAnyScale() {
			SortedSet<string> setCut=new SortedSet<string>(StringComparer.Ordinal);
			int countWindows=0;
			int countLabels=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				DefaultFontOverride.Set(TextFitFontOption.Segoe9,1f);//the program's own default font (Main), whatever another test left
				foreach(ScanType scanType in WindowBuilder.GetScanTypes().Where(x => x.IsUnderLayoutManager)) {
					try {
						using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
						if(builtWindow.LayoutManager==null) {
							continue;
						}
						countWindows++;
						List<Label> listLabels=GetLabels(builtWindow.Root).Where(x => !x.AutoSize && x.Dock==DockStyle.None && GetHeight(x,1f)<=x.Height && GetHeight(x,1f)>=2*GetHeightLine(x,1f)).ToList();
						countLabels+=listLabels.Count;
						foreach(float scale in new[] { 1.25f,1.5f }) {
							builtWindow.LayOutAt(scale);
							foreach(Label label in listLabels.Where(x => GetHeight(x,scale)>x.Height)) {
								setCut.Add(scanType.WindowKey+"\t"+label.Name+"\t"+(scale*100).ToString("0",CultureInfo.InvariantCulture));
							}
						}
					}
					catch(Exception ex) when(!(ex is AssertFailedException)) {
						//A window that needs a database or its caller is not built here (BuilderAndScanTests lists them).
					}
				}
				DefaultFontOverride.Set(TextFitFontOption.Today,1f);
			},TimeSpan.FromMinutes(15));
			Assert.IsTrue(countWindows>500 && countLabels>200,countWindows+" windows, "+countLabels+" labels of several lines");
			string path=Path.Combine(RepoPaths.Root(),"tests","UiRefreshTests","Data","label-lines.tsv");
			List<string> listRows=File.ReadAllLines(path).Where(x => x!="").ToList();
			if(Environment.GetEnvironmentVariable(VARIABLE_WRITE)=="1") {
				File.WriteAllLines(path,listRows.Where(x => x[0]=='#').Concat(setCut),new System.Text.UTF8Encoding(false));
				return;
			}
			listRows.RemoveAll(x => x[0]=='#');
			Assert.AreEqual("",string.Join("\n",setCut.Except(listRows)),"Cut: give the label more room.");
			Assert.AreEqual("",string.Join("\n",listRows.Except(setCut)),"No longer cut: write label-lines.tsv again with "+VARIABLE_WRITE+"=1.");
		}

		///<summary>Clearinghouses: three lines over the grid, 46 px high; at 125% they need 60 and have 57.</summary>
		[TestMethod]
		public void ALabelGrows_AndNothingElseMoves() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using BuiltWindow builtWindow=WindowBuilder.Build(WindowBuilder.GetScanTypes().Single(x => x.Type==typeof(FormClearinghouses)));
				Label labelGuide=GetLabels(builtWindow.Root).Single(x => x.Name=="labelGuide");
				List<Control> listOthers=labelGuide.Parent!.Controls.Cast<Control>().Where(x => x!=labelGuide && x.Dock==DockStyle.None && x.Anchor==(AnchorStyles.Top|AnchorStyles.Left)).ToList();
				Assert.IsTrue(listOthers.Count>0);
				Dictionary<Control,Rectangle> GetBounds() => listOthers.Append(labelGuide).ToDictionary(x => x,x => x.Bounds);
				builtWindow.LayOutAt(1f);
				Dictionary<Control,Rectangle> dictBefore=GetBounds();
				builtWindow.LayOutAt(1.25f);
				Assert.IsTrue(labelGuide.Height>builtWindow.LayoutManager.Scale(dictBefore[labelGuide].Height) && labelGuide.Height>=GetHeight(labelGuide,1.25f),labelGuide.Bounds.ToString());
				foreach(Control control in listOthers) {
					Assert.AreEqual(new Point(builtWindow.LayoutManager.Scale(dictBefore[control].X),builtWindow.LayoutManager.Scale(dictBefore[control].Y)),control.Location,control.Name);
				}
				builtWindow.LayOutAt(1f);
				CollectionAssert.AreEqual(dictBefore.Values.ToList(),GetBounds().Values.ToList(),"Back at 100% as before.");
			});
		}

		private static IEnumerable<Label> GetLabels(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => (x is Label label && label.Text!="" ? new[] { label } : Array.Empty<Label>()).Concat(GetLabels(x)));
		}

		///<summary>As Windows paints it at the scale, in a process of any dpi.</summary>
		private static Font GetFont(Label label,float scale) {
			return new Font(label.Font.FontFamily,label.Font.SizeInPoints*scale*96f/CodeBase.UiPixels.DpiOfWindows,label.Font.Style);
		}

		private static int GetHeight(Label label,float scale) {
			using Font font=GetFont(label,scale);
			return TextRenderer.MeasureText(label.Text,font,new Size(label.Width-label.Padding.Horizontal,int.MaxValue),FLAGS|(label.UseMnemonic ? 0 : TextFormatFlags.NoPrefix)).Height+label.Padding.Vertical;
		}

		private static int GetHeightLine(Label label,float scale) {
			using Font font=GetFont(label,scale);
			return TextRenderer.MeasureText("Ag",font,Size.Empty,TextFormatFlags.SingleLine).Height;
		}
	}
}
