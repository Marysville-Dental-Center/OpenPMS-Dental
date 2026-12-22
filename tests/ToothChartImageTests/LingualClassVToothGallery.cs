// Gallery G-LINGUAL-V, the tooth chart (docs/specs/lingual-class-v.md; package LINGUAL-V; owner, 2026-12-22): the WPF tooth chart at the Chart
// module's size (410x307) and at 150% (615x461), with fictional procedures in the treatment-planned colour: a facial Class V (V) on #30 and #8,
// and on #19 and #9 the lingual surface. Before: L, the whole lingual surface, the nearest a lingual Class V could be charted. After: L5, the
// lingual Class V, painted as the band at the lingual gum line (seen in the occlusal view). Opt-in: OPMS_LINGUAL_V_GALLERY names the folder.
// Files lcv-teeth-<before|after>-<100|150>.png.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using SparksToothChart;

namespace ToothChartImageTests {
	[TestClass]
	public class LingualClassVToothGallery {
		public const string VARIABLE_FOLDER="OPMS_LINGUAL_V_GALLERY";

		[TestMethod]
		public void Gallery_LingualClassVTeeth_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for gallery G-LINGUAL-V.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			StaRunner.Run(() => {
				foreach((string state,string surfLingual) in new[] { ("before","L"),("after","L5") }) {
					foreach((Size size,string suffix) in new[] { (new Size(410,307),"100"),(new Size(615,461),"150") }) {
						using ToothChartWrapper wrapper=WpfCharts.CreateWrapper(size);
						ToothChartRelay relay=WpfCharts.CreateRelay(wrapper);
						relay.BeginUpdate();
						relay.SetOrthoMode(false);
						relay.SetToothNumberingNomenclature(ToothNumberingNomenclature.Universal);
						relay.ColorBackgroundMain=ChartScenes.ModuleBackground;
						relay.ColorText=ChartScenes.ModuleText;
						relay.ColorTextHighlightFore=ChartScenes.ModuleTextHighlight;
						relay.ColorTextHighlightBack=ChartScenes.ModuleBackHighlight;
						relay.ColorDrawing=Color.Black;
						relay.ResetTeeth();
						Color colorTp=ChartScenes.TP.Dark;
						relay.SetSurfaceColors("30","V",colorTp);
						relay.SetSurfaceColors("8","V",colorTp);
						relay.SetSurfaceColors("19",surfLingual,colorTp);
						relay.SetSurfaceColors("9",surfLingual,colorTp);
						relay.EndUpdate();
						int countBefore=ToothChartWrapper.GetCountFallbackMessages();
						using(Bitmap bitmap=relay.GetBitmap()) {
							string failure=WpfCharts.GetFallbackFailure(suffix,countBefore);
							if(failure!=null) {
								listFailed.Add(failure);
								continue;
							}
							bitmap.Save(Path.Combine(folder,"lcv-teeth-"+state+"-"+suffix+".png"),ImageFormat.Png);
						}
					}
				}
			});
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}
	}
}
