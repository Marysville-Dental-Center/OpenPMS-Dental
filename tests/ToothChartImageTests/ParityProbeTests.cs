// The parity probes of the WPF chart against today's DirectX pictures (package TC-3, docs/specs/wpf-tooth-chart-plan.md section 7): surface colours
// at every tooth's surface centres, and the boxes of the numbers, the sealant "S" and the watch "W" within one pixel.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using SparksToothChart;
using SparksToothChart.Wpf3D;

namespace ToothChartImageTests {
	///<summary>Every chart scene that TC-0 recorded in DirectX, at each recorded size, probed in the WPF picture and in the DirectX picture. The WPF
	///pictures are the committed baselines of this runtime and bitness (WpfCharts.ForThisBitness: Baselines\wpf-net48 in a 32-bit process, its x64 copy
	///in Baselines\wpf-net48-x64 on .NET Framework x64, Baselines\wpf-net10-x64 on .NET 10 x64), the same set ChartScenes_MatchTheWpfBaselines checks
	///against fresh renders; with OPMS_PARITY_FRESH=1 the probes render every scene again instead (for tuning, before the baselines are recorded). Each test writes its results
	///per scene group to %TEMP%\ToothChartImageTests (parity-probes.txt, parity-text.txt) and fails on any difference the allowance list does not
	///cover, or on an allowance that covers nothing.</summary>
	[TestClass]
	public class ParityProbeTests {
		public const string EnvFresh="OPMS_PARITY_FRESH";
		///<summary>A text box of the WPF chart is where DirectX's is when every edge of its ink is within this many pixels.</summary>
		public const int MaxTextEdgePixels=1;

		[TestMethod]
		public void ParityProbes_SurfaceCentres_MatchTheDirectXRecordings() {
			List<ParityProbeOutcome> listOutcomes=new List<ParityProbeOutcome>();
			List<string> listMissing=new List<string>();
			ForEachRecordedPicture((scene,chartSize,wrapper,arrayDirectX,arrayWpf) => {
				List<ParityProbePoint> listPoints=ParityProbes.GetPoints(wrapper.TcData);
				listOutcomes.AddRange(ParityProbes.Probe(scene,chartSize,listPoints,arrayDirectX,arrayWpf,wrapper.TcData.ColorBackground));
			},listMissing);
			List<ParityProbeOutcome> listFailed=listOutcomes.Where(x => x.Failure!=null && x.Allowance==null).ToList();
			List<ParityProbeOutcome> listAllowed=listOutcomes.Where(x => x.Failure!=null && x.Allowance!=null).ToList();
			StringBuilder sb=new StringBuilder();
			sb.AppendLine("Parity probes of the WPF chart against the DirectX recordings (plan section 7): "+listOutcomes.Count+" probes, "
				+listOutcomes.Count(x => x.Failure==null)+" pass, "+listAllowed.Count+" differ and are allowed, "+listFailed.Count+" fail.");
			sb.AppendLine("Rules: hue within "+ParityProbes.MaxHueDegrees+" degrees for a coloured sample, lightness within "+ParityProbes.MaxLightnessPoints
				+" points, tooth versus background agreed at missing and hidden teeth; a surface sample is the mean of 3x3 pixels at the surface centre, "
				+"a line or X sample one pixel.");
			sb.AppendLine("WPF pictures: "+(IsFresh()?"rendered again ("+EnvFresh+"=1)":"the committed baselines"));
			sb.AppendLine("By scene group:");
			AppendPerGroup(sb,listOutcomes,x => x.SceneGroup,x => x.Failure==null,x => x.Failure!=null && x.Allowance!=null);
			sb.AppendLine("By kind of probe:");
			AppendPerGroup(sb,listOutcomes,x => x.Probe.Kind.ToString(),x => x.Failure==null,x => x.Failure!=null && x.Allowance!=null);
			sb.AppendLine("By size:");
			AppendPerGroup(sb,listOutcomes,x => x.SizeName,x => x.Failure==null,x => x.Failure!=null && x.Allowance!=null);
			foreach(var group in listOutcomes.Where(x => x.Probe.IsToothDrawn).GroupBy(x => x.Probe.Kind)) {
				sb.AppendLine("Lightness of WPF minus DirectX, "+group.Key+": mean "+group.Select(x => GetLightnessDelta(x)).Average().ToString("0.0",CultureInfo.InvariantCulture)
					+" points, largest "+group.Select(x => Math.Abs(GetLightnessDelta(x))).Max().ToString("0.0",CultureInfo.InvariantCulture)+".");
			}
			foreach(ParityAllowance parityAllowance in ParityProbes.Allowances) {
				sb.AppendLine("Allowance ("+listAllowed.Count(x => x.Allowance==parityAllowance)+" probes): "+parityAllowance);
			}
			foreach(ParityProbeOutcome outcome in listAllowed) {
				sb.AppendLine("Allowed: "+outcome);
			}
			foreach(ParityProbeOutcome outcome in listFailed.Take(400)) {
				sb.AppendLine("Failed: "+outcome);
			}
			foreach(string missing in listMissing) {
				sb.AppendLine("Missing: "+missing);
			}
			WpfCharts.WriteEvidence("parity-probes.txt",sb.ToString());
			Assert.AreEqual(0,listMissing.Count,"Pictures missing:\r\n"+string.Join("\r\n",listMissing));
			Assert.IsTrue(listOutcomes.Count>15000,"Probes: "+listOutcomes.Count);
			foreach(ProbeKind probeKind in Enum.GetValues(typeof(ProbeKind))) {
				Assert.IsTrue(listOutcomes.Count(x => x.Probe.Kind==probeKind)>=20,"Probes of "+probeKind+": "+listOutcomes.Count(x => x.Probe.Kind==probeKind));
			}
			//The known-difference allowances stay listed when their scenes' probes happen to agree (the covered part may miss the probe point);
			//every other allowance must still cover a probe, or it goes.
			List<ParityAllowance> listUnused=ParityProbes.Allowances.Where(x => !x.IsKnownDifference && !listAllowed.Any(y => y.Allowance==x)).ToList();
			Assert.AreEqual(0,listUnused.Count,"Allowances that cover nothing (remove them): "+string.Join("; ",listUnused.Select(x => x.SceneName)));
			Assert.AreEqual(0,listFailed.Count,listFailed.Count+" probes differ from DirectX:\r\n"+string.Join("\r\n",listFailed.Take(60)));
		}

		[TestMethod]
		public void ParityProbes_NumbersAndMarks_SitWhereDirectXDrawsThem_WithinOnePixel() {
			List<TextBoxOutcome> listOutcomes=new List<TextBoxOutcome>();
			List<string> listMissing=new List<string>();
			ForEachRecordedPicture((scene,chartSize,wrapper,arrayDirectX,arrayWpf) => {
				ToothScene toothScene=ToothSceneBuilder.Build(wrapper.TcData);
				//TC-3c (PT-1) took out the white W that DirectX draws behind the coloured one as an outline; the probes never compared it (its colour is
				//the colour of the enamel and the numbers' highlight) and still compare the coloured W's ink with DirectX's.
				foreach(ToothSceneItem2D item in toothScene.Items2D.Where(x => x.Kind==ChartItem2DKind.Text)) {
					TextBoxOutcome outcome=ProbeText(scene,chartSize,wrapper.TcData,item,arrayDirectX,arrayWpf);
					if(outcome!=null) {
						listOutcomes.Add(outcome);
					}
				}
			},listMissing);
			foreach(TextBoxOutcome outcome in listOutcomes.Where(x => x.Failure!=null)) {
				outcome.Allowance=TextAllowances.FirstOrDefault(x => x.Covers(outcome));
			}
			List<TextBoxOutcome> listFailed=listOutcomes.Where(x => x.Failure!=null && x.Allowance==null).ToList();
			List<TextBoxOutcome> listAllowed=listOutcomes.Where(x => x.Failure!=null && x.Allowance!=null).ToList();
			StringBuilder sb=new StringBuilder();
			sb.AppendLine("Text boxes of the WPF chart against the DirectX recordings: "+listOutcomes.Count+" numbers and marks, "+listAllowed.Count+" off and allowed, "
				+listFailed.Count+" with an edge of their ink more than "+MaxTextEdgePixels+" pixel from DirectX's.");
			AppendPerGroup(sb,listOutcomes,x => x.Kind,x => x.Failure==null,x => x.Failure!=null && x.Allowance!=null);
			sb.AppendLine("By size:");
			AppendPerGroup(sb,listOutcomes,x => x.SizeName,x => x.Failure==null,x => x.Failure!=null && x.Allowance!=null);
			foreach(TextAllowance textAllowance in TextAllowances) {
				sb.AppendLine("Allowance ("+listAllowed.Count(x => x.Allowance==textAllowance)+" boxes): "+textAllowance);
			}
			foreach(TextBoxOutcome outcome in listAllowed) {
				sb.AppendLine("Allowed: "+outcome);
			}
			foreach(var group in listOutcomes.GroupBy(x => x.Kind)) {
				sb.AppendLine(group.Key+": mean edge offsets WPF minus DirectX left "+Mean(group,x => x.DeltaLeft)+", top "+Mean(group,x => x.DeltaTop)+", right "
					+Mean(group,x => x.DeltaRight)+", bottom "+Mean(group,x => x.DeltaBottom));
			}
			foreach(TextBoxOutcome outcome in listFailed.Take(300)) {
				sb.AppendLine("Failed: "+outcome);
			}
			WpfCharts.WriteEvidence("parity-text.txt",sb.ToString());
			Assert.AreEqual(0,listMissing.Count,"Pictures missing:\r\n"+string.Join("\r\n",listMissing));
			Assert.IsTrue(listOutcomes.Count(x => x.Kind=="number")>5000,"Numbers: "+listOutcomes.Count(x => x.Kind=="number"));
			Assert.IsTrue(listOutcomes.Count(x => x.Kind=="sealant")>50,"Sealants: "+listOutcomes.Count(x => x.Kind=="sealant"));
			Assert.IsTrue(listOutcomes.Count(x => x.Kind=="watch")>20,"Watches: "+listOutcomes.Count(x => x.Kind=="watch"));
			List<TextAllowance> listUnused=TextAllowances.Where(x => !listAllowed.Any(y => y.Allowance==x)).ToList();
			Assert.AreEqual(0,listUnused.Count,"Text allowances that cover nothing (remove them): "+string.Join("; ",listUnused));
			Assert.AreEqual(0,listFailed.Count,listFailed.Count+" text boxes are off:\r\n"+string.Join("\r\n",listFailed.Take(60)));
		}

		///<summary>A reviewed exception of the text boxes, with its reason. ItemSource "*" covers every item of its kind in the scene and size.</summary>
		public class TextAllowance {
			public string SceneName;
			public string SizeName;
			public string Kind;
			public string ItemSource;
			public string Reason;

			public TextAllowance(string sceneName,string sizeName,string kind,string itemSource,string reason) {
				SceneName=sceneName;
				SizeName=sizeName;
				Kind=kind;
				ItemSource=itemSource;
				Reason=reason;
			}

			public bool Covers(TextBoxOutcome outcome) {
				return outcome.SceneName==SceneName && outcome.SizeName==SizeName && outcome.Kind==Kind && (ItemSource=="*" || outcome.ItemSource==ItemSource);
			}

			public override string ToString() {
				return SizeName+"/"+SceneName+" "+(ItemSource=="*"?"every "+Kind:ItemSource)+": "+Reason;
			}
		}

		///<summary>The reviewed exceptions of the text boxes. Each was looked at pixel by pixel in both pictures. Each names the item it covers (the lead
		///accepted the tall sheet's allowance for exactly these three numbers in TC-3's fix round 3), so a fourth number off on that sheet fails.</summary>
		public static readonly List<TextAllowance> TextAllowances=new List<TextAllowance> {
			new TextAllowance("size-sheet-tall","360x480","number","number 1",ReasonSheetTallNumbers),
			new TextAllowance("size-sheet-tall","360x480","number","number 20",ReasonSheetTallNumbers),
			new TextAllowance("size-sheet-tall","360x480","number","number 29",ReasonSheetTallNumbers),
			//TC-5: the long free-text label at 20,140 runs along the row of the upper numbers, which DirectX drew without it. One allowance per number
			//whose ink box the label's ink joins (the numbers that fail without them, fix round 1), so any other number that moves still fails.
			new TextAllowance("text-label-long","410x307","number","number 5",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","410x307","number","number 9",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","410x307","number","number 11",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 2",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 3",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 4",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 5",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 6",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 7",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 8",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 9",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 10",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 11",ReasonFreeTextOverNumbers),
			new TextAllowance("text-label-long","500x370","number","number 12",ReasonFreeTextOverNumbers),
			//TC-3c (LOOK-2): the numbers next to an unerupted tooth, which DirectX 9 draws dark (half colour) and the WPF chart pale (half-transparent).
			//One allowance per number that fails without them (the first recording, tc3c-record-1), so any other number that moves still fails.
			new TextAllowance("unerupted-third-molars","410x307","number","number 1",ReasonUneruptedNextToNumbers),
			new TextAllowance("unerupted-third-molars","410x307","number","number 16",ReasonUneruptedNextToNumbers),
			new TextAllowance("unerupted-third-molars","410x307","number","number 17",ReasonUneruptedNextToNumbers),
			new TextAllowance("unerupted-third-molars","410x307","number","number 32",ReasonUneruptedNextToNumbers),
			new TextAllowance("unerupted-third-molars","500x370","number","number 1",ReasonUneruptedNextToNumbers),
			new TextAllowance("unerupted-third-molars","500x370","number","number 16",ReasonUneruptedNextToNumbers),
			new TextAllowance("unerupted-third-molars","500x370","number","number 17",ReasonUneruptedNextToNumbers),
			new TextAllowance("unerupted-third-molars","500x370","number","number 32",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number 5",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number 7",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number 10",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number 12",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number 20",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number 29",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number D",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","410x307","number","number G",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","500x370","number","number 5",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","500x370","number","number 12",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","500x370","number","number 20",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","500x370","number","number 29",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","500x370","number","number D",ReasonUneruptedNextToNumbers),
			new TextAllowance("missing-and-hidden-primary","500x370","number","number G",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","410x307","number","number 6",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","410x307","number","number 11",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","410x307","number","number 22",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","410x307","number","number 27",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","500x370","number","number 6",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","500x370","number","number 11",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","500x370","number","number 22",ReasonUneruptedNextToNumbers),
			new TextAllowance("shifto-unerupted","500x370","number","number 27",ReasonUneruptedNextToNumbers),
			//TC-6: the retained roots' occlusal crescents (RR-1) and ortho mode's layout (ORTHO-1) beside these numbers.
			new TextAllowance("retained-root-statuses","410x307","number","number 3",ReasonRetainedRootNextToNumbers),
			new TextAllowance("retained-root-statuses","410x307","number","number 14",ReasonRetainedRootNextToNumbers),
			new TextAllowance("ortho-mode","500x370","number","number 3",ReasonOrthoModeNextToNumbers),
			new TextAllowance("ortho-mode","500x370","number","number 14",ReasonOrthoModeNextToNumbers),
		};

		///<summary>The reviewed exceptions of a 64-bit process only (S3b-5W), added to TextAllowances there and absent in a 32-bit one, where these
		///boxes are within one pixel (and an allowance that covers nothing fails).</summary>
		public static readonly List<TextAllowance> TextAllowances64Bit=new List<TextAllowance> {
			new TextAllowance("colour-custom-chart-colours","410x307","number","number 5",ReasonNumberFive64Bit),
			new TextAllowance("select-whole-arch","410x307","number","number 5",ReasonNumberFive64Bit),
		};

		static ParityProbeTests() {
			if(Environment.Is64BitProcess) {
				TextAllowances.AddRange(TextAllowances64Bit);
			}
		}

		private const string ReasonNumberFive64Bit="A 64-bit difference of place, the owner's question 2 of gallery G5 (TC-10, S3b-5W): every 64-bit process "
			+"(.NET Framework x64 and .NET 10 x64 alike; this \"5\" has the same pixels in Baselines\\wpf-net48-x64 and wpf-net10-x64) puts tooth 5's number "
			+"one pixel right of the 32-bit picture, because ToothSceneBuilder.AddText rounds a single-precision projection that lands on a pixel border "
			+"(x87 in the 32-bit JIT, SSE in every 64-bit one). On this scene's colours (the selection highlight, the custom chart colours) the faint left "
			+"column of the moved glyph falls under the 0.4 ink threshold, so the ink box's left edge reads 2 pixels from DirectX's (120 against 122; the "
			+"32-bit picture's is within 1); the glyph itself is the 32-bit one, one pixel over. Remove these two if the rounding is changed to give the "
			+"32-bit place again.";

		private const string ReasonRetainedRootNextToNumbers="On purpose, not a difference of place (TC-6, RR-1): the WPF chart draws this tooth's retained "
			+"root as Open Dental does, its root alone in the status colour, which in the occlusal row is a dark crescent right above the number; its "
			+"pixels in the search box count as the number's ink and the WPF ink box grows upward by 2 to 3 pixels. DirectX 9 drew the whole tooth there, "
			+"pale. The glyphs sit in the same cells.";

		private const string ReasonOrthoModeNextToNumbers="On purpose, not a difference of place (TC-6, ORTHO-1): in ortho mode the WPF chart draws no "
			+"occlusal row, as Open Dental's ortho mode, so the shaded occlusal teeth that DirectX 9 drew right above these numbers no longer count as their "
			+"ink and the WPF ink box is 3 pixels shorter at the top. The numbers sit in the same cells.";

		private const string ReasonUneruptedNextToNumbers="On purpose, not a difference of place (TC-3c, LOOK-2): the unerupted tooth beside this number "
			+"is dark (half colour) in DirectX 9's picture, so its dark pixels in the search box count as the number's ink and DirectX's ink box grows by "
			+"up to 3 pixels; the WPF chart draws the tooth pale and half-transparent, as Open Dental's DirectX 11 chart, so only the number's own ink "
			+"counts. The glyphs sit in the same cells (looked at in both pictures: number 1 of unerupted-third-molars at 410x307).";

		private const string ReasonFreeTextOverNumbers="New drawing, not a difference of place (TC-5): the free-text label of this scene is drawn over "
			+"the row of the upper numbers, which DirectX drew without it, so the label's black ink joins the numbers' ink in the search box.";

		private const string ReasonSheetTallNumbers="The tall sheet's numbers use the D3DX font 13/5, which GDI condenses; the WPF chart scales Arial across to "
			+"GDI's width of each number (about 0.86), which puts the 1-pixel stems of these small digits between two pixels, so their ink is lighter and the "
			+"ink box shrinks (its bottom edge 3 to 5 pixels in). The glyphs sit in the same cells (checked pixel by pixel; the gallery G1 shows the scene).";

		[TestMethod]
		public void CentreLineAndHighlightBoxes_FillThePixelsDirectXFills() {
			//TC-3 snaps the 2D layer's axis-aligned rectangles to the pixels DirectX fills (ToothSceneItem2D.SnapToDirectXPixels). Checked on every
			//recorded picture without drawings (a stroke may cross the line) where the item's colour is not the background's: the centre line fills the
			//same rows as DirectX's at five columns, exactly; each highlight box's top row and its left and right ends on the row below it (above the number's
			//glyphs) are within one pixel of DirectX's (D3D's own subpixel snapping can put an edge a pixel over).
			List<string> listFailures=new List<string>();
			List<string> listOffByOne=new List<string>();
			int countLines=0;
			int countBoxes=0;
			List<string> listMissing=new List<string>();
			ForEachRecordedPicture((scene,chartSize,wrapper,arrayDirectX,arrayWpf) => {
				if(wrapper.TcData.DrawingSegmentList.Count>0) {
					return;
				}
				ToothScene toothScene=ToothSceneBuilder.Build(wrapper.TcData);
				foreach(ToothSceneItem2D item in toothScene.Items2D.Where(x => x.Source==ToothSceneBuilder.SourceCentreLine || x.Source.StartsWith("highlight of "))) {
					//TC-3c (LOOK-4): the WPF centre line is in the chart's text colour on purpose, where DirectX 9 drew it white, so its rows are found by
					//white in the DirectX recording and by the text colour in the WPF picture: the same pixels are still compared.
					Color colorDirectX=item.Source==ToothSceneBuilder.SourceCentreLine ? Color.White : item.Color;
					if(colorDirectX.ToArgb()==toothScene.ColorBackground.ToArgb() || item.Color.ToArgb()==toothScene.ColorBackground.ToArgb()) {
						continue;//white on the printouts' white: nothing to see
					}
					string name=chartSize.FolderName+"/"+scene.Name+" "+item.Source;
					foreach(PointF[] arrayPoints in item.Polygons) {
						Rectangle rectangle=Rectangle.FromLTRB((int)arrayPoints.Min(x => x.X),(int)arrayPoints.Min(x => x.Y),(int)arrayPoints.Max(x => x.X),
							(int)arrayPoints.Max(x => x.Y));
						if(item.Source==ToothSceneBuilder.SourceCentreLine) {
							countLines++;
							foreach(int x in new[] { rectangle.Left+3,rectangle.Left+rectangle.Width/4,rectangle.Left+rectangle.Width/2,rectangle.Left+3*rectangle.Width/4,
								rectangle.Right-4 })
							{
								int[] arrayDirectXRows=GetRun(arrayDirectX,chartSize.Size,colorDirectX,x,(rectangle.Top+rectangle.Bottom-1)/2,false);
								int[] arrayWpfRows=GetRun(arrayWpf,chartSize.Size,item.Color,x,(rectangle.Top+rectangle.Bottom-1)/2,false);
								if(!arrayDirectXRows.SequenceEqual(arrayWpfRows)) {
									listFailures.Add(name+" at column "+x+": DirectX fills rows "+Describe(arrayDirectXRows)+", WPF "+Describe(arrayWpfRows));
								}
							}
							continue;
						}
						countBoxes++;
						int yTop=rectangle.Top;
						int xMiddle=(rectangle.Left+rectangle.Right)/2;
						int[] arrayDirectXColumns=GetRun(arrayDirectX,chartSize.Size,item.Color,xMiddle,yTop+1,true);
						int[] arrayWpfColumns=GetRun(arrayWpf,chartSize.Size,item.Color,xMiddle,yTop+1,true);
						int[] arrayDirectXTop=GetRun(arrayDirectX,chartSize.Size,item.Color,xMiddle,yTop+1,false);
						int[] arrayWpfTop=GetRun(arrayWpf,chartSize.Size,item.Color,xMiddle,yTop+1,false);
						int worst=Math.Max(Math.Max(Math.Abs(arrayDirectXColumns[0]-arrayWpfColumns[0]),Math.Abs(arrayDirectXColumns[1]-arrayWpfColumns[1])),
							Math.Abs(arrayDirectXTop[0]-arrayWpfTop[0]));
						string text=name+": DirectX columns "+Describe(arrayDirectXColumns)+" from row "+arrayDirectXTop[0]+", WPF "+Describe(arrayWpfColumns)+" from row "
							+arrayWpfTop[0];
						if(worst>1) {
							listFailures.Add(text);
						}
						else if(worst==1) {
							listOffByOne.Add(text);
						}
					}
				}
			},listMissing);
			WpfCharts.WriteEvidence("parity-crisp.txt","Centre lines and highlight boxes against DirectX: "+countLines+" centre lines (rows exactly as DirectX's at five "
				+"columns), "+countBoxes+" highlight boxes ("+listOffByOne.Count+" with an edge one pixel over, "+listFailures.Count+" off by more).\r\n"
				+string.Join("\r\n",listFailures.Take(100).Select(x => "Failed: "+x).Concat(listOffByOne.Select(x => "One pixel: "+x))));
			Assert.AreEqual(0,listMissing.Count,"Pictures missing:\r\n"+string.Join("\r\n",listMissing));
			Assert.IsTrue(countLines>100 && countBoxes>40,"Lines "+countLines+", boxes "+countBoxes);
			Assert.IsTrue(listOffByOne.Count*10<=countBoxes,"More than a tenth of the boxes have an edge a pixel over: "+listOffByOne.Count+" of "+countBoxes);
			Assert.AreEqual(0,listFailures.Count,listFailures.Count+" are off:\r\n"+string.Join("\r\n",listFailures.Take(40)));
		}

		///<summary>The first and last row (or column, isHorizontal) of the run of pixels of exactly the colour through (x,y); {y,y-1} (an empty run)
		///when that pixel is not of the colour.</summary>
		private static int[] GetRun(byte[] arrayPixelsArgb,Size size,Color color,int x,int y,bool isHorizontal) {
			Func<int,int,bool> funcIs=(xPixel,yPixel) => {
				if(xPixel<0 || yPixel<0 || xPixel>=size.Width || yPixel>=size.Height) {
					return false;
				}
				int index=(yPixel*size.Width+xPixel)*4;
				return arrayPixelsArgb[index+2]==color.R && arrayPixelsArgb[index+1]==color.G && arrayPixelsArgb[index]==color.B;
			};
			int start=isHorizontal?x:y;
			if(!(isHorizontal?funcIs(x,y):funcIs(x,y))) {
				return new[] { start,start-1 };
			}
			int first=start;
			int last=start;
			while(isHorizontal?funcIs(first-1,y):funcIs(x,first-1)) {
				first--;
			}
			while(isHorizontal?funcIs(last+1,y):funcIs(x,last+1)) {
				last++;
			}
			return new[] { first,last };
		}

		private static string Describe(int[] arrayRun) {
			return arrayRun[1]<arrayRun[0]?"none":arrayRun[0]+"-"+arrayRun[1];
		}

		private static double GetLightnessDelta(ParityProbeOutcome outcome) {
			return (ParityProbes.GetLightness(outcome.ColorWpf)-ParityProbes.GetLightness(outcome.ColorDirectX))*100;
		}

		private static string Mean<T>(IEnumerable<T> list,Func<T,int> func) {
			return list.Select(x => (double)func(x)).DefaultIfEmpty(0).Average().ToString("0.00",CultureInfo.InvariantCulture);
		}

		private static void AppendPerGroup<T>(StringBuilder sb,List<T> listOutcomes,Func<T,string> funcGroup,Func<T,bool> funcPass,Func<T,bool> funcAllowed) {
			foreach(var group in listOutcomes.GroupBy(funcGroup)) {
				sb.AppendLine("  "+group.Key+": "+group.Count()+" probes, "+group.Count(funcPass)+" pass, "+group.Count(funcAllowed)+" allowed, "
					+group.Count(x => !funcPass(x) && !funcAllowed(x))+" fail");
			}
		}

		private static bool IsFresh() {
			return Environment.GetEnvironmentVariable(EnvFresh)=="1";
		}

		///<summary>Runs action for every chart scene at every size that has a DirectX recording, on an STA thread, with a Wpf3D wrapper of that size
		///holding the scene's data, the DirectX picture's pixels and the WPF picture's pixels (the committed baseline, or a fresh render with
		///OPMS_PARITY_FRESH=1). A picture that is missing is added to listMissing.</summary>
		private static void ForEachRecordedPicture(Action<ChartScene,ChartSize,ToothChartWrapper,byte[],byte[]> action,List<string> listMissing) {
			bool isFresh=IsFresh();
			StaRunner.Run(() => {
				foreach(ChartSize chartSize in WpfCharts.GetChartSizes()) {
					using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(chartSize.Size);
					ToothChartRelay relay=WpfCharts.CreateRelay(wrapper);
					//A scene added after TC-0's recording (TC-5 on) shows what DirectX never drew, so it has no DirectX picture to compare with.
					foreach(ChartScene scene in WpfCharts.GetChartScenes().Where(x => x.HasLegacyRecording && ChartScenes.GetSizes(x).Contains(chartSize))) {
						string name=chartSize.FolderName+"/"+scene.Name;
						string pathDirectX=Path.Combine(TestPaths.BaselinesLegacy,"DirectX",chartSize.FolderName,scene.Name+".png");
						if(!File.Exists(pathDirectX)) {
							listMissing.Add(name+": no DirectX recording");
							continue;
						}
						byte[] arrayWpf;
						if(isFresh) {
							using Bitmap bitmapWpf=WpfCharts.Draw(relay,scene,chartSize.ColorSet);
							arrayWpf=ChartImageCompare.GetPixelsArgb(bitmapWpf);
						}
						else {
							//S3b-5W: the picture of this runtime and bitness, the set ChartScenes_MatchTheWpfBaselines holds against fresh renders.
							string pathWpf=WpfCharts.ForThisBitness(WpfCharts.GetPicturePath(WpfCharts.BaselinesWpf,chartSize,scene));
							if(!File.Exists(pathWpf)) {
								listMissing.Add(name+": no WPF baseline");
								continue;
							}
							ChartScenes.Prepare(relay,scene,chartSize.ColorSet);
							using Bitmap bitmapWpf=WpfImageTests.LoadBitmap(pathWpf);
							arrayWpf=ChartImageCompare.GetPixelsArgb(bitmapWpf);
						}
						using Bitmap bitmapDirectX=WpfImageTests.LoadBitmap(pathDirectX);
						action(scene,chartSize,wrapper,ChartImageCompare.GetPixelsArgb(bitmapDirectX),arrayWpf);
					}
				}
			});
		}

		#region Text boxes
		///<summary>Where one text item's ink is in the two pictures.</summary>
		public class TextBoxOutcome {
			public string Name;
			public string SceneName;
			public string SizeName;
			///<summary>The scene item's Source, for example "number 8".</summary>
			public string ItemSource;
			public TextAllowance Allowance;
			///<summary>"number", "sealant" or "watch".</summary>
			public string Kind;
			public Rectangle BoundsDirectX;
			public Rectangle BoundsWpf;
			public string Failure;

			public int DeltaLeft { get { return BoundsWpf.Left-BoundsDirectX.Left; } }
			public int DeltaTop { get { return BoundsWpf.Top-BoundsDirectX.Top; } }
			public int DeltaRight { get { return BoundsWpf.Right-BoundsDirectX.Right; } }
			public int DeltaBottom { get { return BoundsWpf.Bottom-BoundsDirectX.Bottom; } }

			public override string ToString() {
				return Name+": DirectX "+Describe(BoundsDirectX)+", WPF "+Describe(BoundsWpf)+(Failure==null?"":" ("+Failure+")")
					+(Allowance==null?"":" [allowed]");
			}

			private static string Describe(Rectangle rectangle) {
				return rectangle.Left+","+rectangle.Top+" to "+rectangle.Right+","+rectangle.Bottom;
			}
		}

		///<summary>The ink of one text item in both pictures, searched in its text cell (the D3DX cell: the origin, GDI's width and the font's cell
		///height) and one pixel to each side; not above or below the cell, where the teeth come close. A number's ink is a pixel at least 0.4 of the way from its background to the item's
		///colour than its background (the highlight colour when the tooth is selected); a coloured mark's ink is a coloured pixel within 30 degrees of
		///the mark's hue. Null when DirectX shows no ink there (a mark the scene covers).</summary>
		private static TextBoxOutcome ProbeText(ChartScene scene,ChartSize chartSize,ToothChartData tcData,ToothSceneItem2D item,byte[] arrayDirectX,byte[] arrayWpf) {
			Rectangle rectangleSearch=new Rectangle(item.Origin.X-1,item.Origin.Y,item.WidthPixels+2,item.Font.Height);
			string kind;
			Func<Color,bool> funcIsInk;
			if(item.Source.StartsWith("number ")) {
				kind="number";
				string toothId=item.Source.Substring("number ".Length);
				bool isSelected=tcData.SelectedTeeth.Contains(toothId);
				Color colorText=Color.FromArgb(255,item.Color);
				Color colorBack=isSelected?tcData.ColorBackHighlight:tcData.ColorBackground;
				//0.4, not 0.5: D3DX's edge pixels are a little darker than WPF's grayscale ones (its glyph coverage has another gamma), so a pixel
				//half covered in both lies on either side of 0.5. And near the line between the two colours: the chart's background around a
				//highlight box lies 0.4 of the way from white to red, but far from that line.
				funcIsInk=color => GetProjection(color,colorBack,colorText)>=0.4 && GetDistanceFromLine(color,colorBack,colorText)<=48;
			}
			else if(item.Source.StartsWith("sealant ")) {
				kind="sealant";
				funcIsInk=GetIsHueInk(item.Color);
			}
			else if(item.Source.StartsWith("watch ")) {
				kind="watch";
				funcIsInk=GetIsHueInk(item.Color);
			}
			else {
				return null;
			}
			if(funcIsInk==null) {
				return null;//a grey mark: no hue to find it by
			}
			Rectangle? rectangleDirectX=GetInkBounds(arrayDirectX,chartSize.Size,rectangleSearch,funcIsInk);
			if(rectangleDirectX==null) {
				return null;
			}
			TextBoxOutcome outcome=new TextBoxOutcome();
			outcome.Name=chartSize.FolderName+"/"+scene.Name+" "+item.Source+" \""+item.Text+"\"";
			outcome.SceneName=scene.Name;
			outcome.SizeName=chartSize.FolderName;
			outcome.ItemSource=item.Source;
			outcome.Kind=kind;
			outcome.BoundsDirectX=rectangleDirectX.Value;
			Rectangle? rectangleWpf=GetInkBounds(arrayWpf,chartSize.Size,rectangleSearch,funcIsInk);
			if(rectangleWpf==null) {
				outcome.Failure="no ink in the WPF picture";
				return outcome;
			}
			outcome.BoundsWpf=rectangleWpf.Value;
			int worst=new[] { outcome.DeltaLeft,outcome.DeltaTop,outcome.DeltaRight,outcome.DeltaBottom }.Max(x => Math.Abs(x));
			if(worst>MaxTextEdgePixels) {
				outcome.Failure="an edge "+worst+" pixels off";
			}
			return outcome;
		}

		///<summary>How far color lies from colorFrom toward colorTo, 0 at colorFrom and 1 at colorTo (the projection on the line between them).</summary>
		public static double GetProjection(Color color,Color colorFrom,Color colorTo) {
			double dr=colorTo.R-colorFrom.R;
			double dg=colorTo.G-colorFrom.G;
			double db=colorTo.B-colorFrom.B;
			double length2=dr*dr+dg*dg+db*db;
			if(length2==0) {
				return 0;
			}
			return ((color.R-colorFrom.R)*dr+(color.G-colorFrom.G)*dg+(color.B-colorFrom.B)*db)/length2;
		}

		///<summary>How far color lies from the line through colorFrom and colorTo, in RGB units.</summary>
		public static double GetDistanceFromLine(Color color,Color colorFrom,Color colorTo) {
			double t=GetProjection(color,colorFrom,colorTo);
			double r=colorFrom.R+t*(colorTo.R-colorFrom.R)-color.R;
			double g=colorFrom.G+t*(colorTo.G-colorFrom.G)-color.G;
			double b=colorFrom.B+t*(colorTo.B-colorFrom.B)-color.B;
			return Math.Sqrt(r*r+g*g+b*b);
		}

		private static Func<Color,bool> GetIsHueInk(Color colorMark) {
			if(!ParityProbes.IsColoured(colorMark)) {
				return null;
			}
			float hueMark=colorMark.GetHue();
			return color => color.GetSaturation()>=0.3 && color.GetBrightness()>0.08 && color.GetBrightness()<0.92
				&& ParityProbes.GetHueDifference(color.GetHue(),hueMark)<=30;
		}

		///<summary>The bounds of the ink pixels inside rectangleSearch (cut to the picture), or null when there are none. Right and Bottom are one past
		///the last ink pixel.</summary>
		public static Rectangle? GetInkBounds(byte[] arrayPixelsArgb,Size size,Rectangle rectangleSearch,Func<Color,bool> funcIsInk) {
			Rectangle rectangle=Rectangle.Intersect(rectangleSearch,new Rectangle(Point.Empty,size));
			int left=int.MaxValue;
			int top=int.MaxValue;
			int right=int.MinValue;
			int bottom=int.MinValue;
			for(int y=rectangle.Top;y<rectangle.Bottom;y++) {
				for(int x=rectangle.Left;x<rectangle.Right;x++) {
					int index=(y*size.Width+x)*4;
					Color color=Color.FromArgb(255,arrayPixelsArgb[index+2],arrayPixelsArgb[index+1],arrayPixelsArgb[index]);
					if(!funcIsInk(color)) {
						continue;
					}
					left=Math.Min(left,x);
					top=Math.Min(top,y);
					right=Math.Max(right,x+1);
					bottom=Math.Max(bottom,y+1);
				}
			}
			if(left==int.MaxValue) {
				return null;
			}
			return Rectangle.FromLTRB(left,top,right,bottom);
		}
		#endregion Text boxes
	}
}
