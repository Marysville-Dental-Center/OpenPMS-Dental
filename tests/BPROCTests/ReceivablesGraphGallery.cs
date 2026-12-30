// The picture of the text in place of the accounts receivable graph, for a user who may not see it (docs/port-notes/REPORTS-ALL.md): Graphic Reports with its default tab, at 100% and at 150%.
// The window is a plain one that Windows scales, so at 150% the picture is made with its sizes and fonts at one and a half, as Windows does it.
// Opt-in: OPMS_RECEIVABLES_GRAPH_GALLERY names the folder of the pictures. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalGraph;
using OpenPmsDentalGraph.Cache;

namespace BPROCTests {
	[TestClass]
	public class ReceivablesGraphGallery {
		public const string VARIABLE_FOLDER="OPMS_RECEIVABLES_GRAPH_GALLERY";

		[TestMethod]
		[Timeout(300000)]
		public void GraphicReports_WithoutThePermissionForAllProviders() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ProcDb.Begin();
			Directory.CreateDirectory(folder);
			bool useProvFilterWas=DashboardCache.UseProvFilter;
			try {
				foreach(int percent in new[] { 100,150 }) {
					WindowRig.Run(() => {
						using FormDashboardEditTab formDashboardEditTab=new FormDashboardEditTab(0,true) { StartPosition=FormStartPosition.Manual,Location=new Point(-8000,0),ShowInTaskbar=false,
							WindowState=FormWindowState.Normal,IsEditMode=false };
						formDashboardEditTab.Show();
						formDashboardEditTab.Size=new Size(1200,760);
						Wait(3000);
						if(percent!=100) {
							Enlarge(formDashboardEditTab,percent/100f);
							Wait(500);
						}
						Control labelNotShown=All(formDashboardEditTab).Single(x => x.Name=="labelNotShown");
						string chain="";
						for(Control? control=labelNotShown;control!=null;control=control.Parent) {
							chain+=control.GetType().Name+" "+control.Bounds+" "+(control.Visible ? "" : "hidden ")+"\n";
						}
						Assert.IsTrue(labelNotShown.Visible && labelNotShown.Width>50,chain);
						Assert.AreEqual(labelNotShown.Parent!.ClientSize,labelNotShown.Size,"The reason alone, in the whole cell.");
						Assert.IsFalse(labelNotShown.Parent.Controls.Cast<Control>().Any(x => x!=labelNotShown && x.Visible),"No empty box.");
						using Bitmap bitmap=new Bitmap(formDashboardEditTab.ClientSize.Width,formDashboardEditTab.ClientSize.Height);
						using(Graphics graphics=Graphics.FromImage(bitmap)) {
							graphics.Clear(formDashboardEditTab.BackColor);
							Draw(graphics,formDashboardEditTab,Point.Empty);
						}
						bitmap.Save(Path.Combine(folder,"graphic-reports-receivables-not-shown-"+percent+".png"),System.Drawing.Imaging.ImageFormat.Png);
						formDashboardEditTab.Close();
					});
				}
			}
			finally {
				DashboardCache.UseProvFilter=useProvFilterWas;
			}
			Assert.AreEqual(2,Directory.GetFiles(folder,"*.png").Length);
		}

		private static IEnumerable<Control> All(Control control) {
			return control.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(All(x)));
		}

		///<summary>Each control by itself: the tab control does not draw what is in its pages into a picture.</summary>
		private static void Draw(Graphics graphics,Control controlParent,Point origin) {
			foreach(Control control in controlParent.Controls.Cast<Control>().Reverse().Where(x => x.Visible && x.Width>0 && x.Height>0)) {
				Point point=new Point(origin.X+control.Left,origin.Y+control.Top);
				using(Bitmap bitmap=new Bitmap(control.Width,control.Height)) {
					control.DrawToBitmap(bitmap,new Rectangle(Point.Empty,control.Size));
					graphics.DrawImageUnscaled(bitmap,point);
				}
				System.Drawing.Drawing2D.GraphicsState graphicsState=graphics.Save();
				graphics.IntersectClip(new Rectangle(point,control.Size));
				Draw(graphics,control,new Point(point.X+control.ClientRectangle.X+(control.Width-control.ClientSize.Width)/2,point.Y+(control.Height-control.ClientSize.Height)/2));
				graphics.Restore(graphicsState);
			}
		}

		private static void Wait(int milliseconds) {
			for(int i=0;i<milliseconds/50;i++) {
				Application.DoEvents();
				System.Threading.Thread.Sleep(50);
			}
		}

		private static void Enlarge(Form form,float factor) {
			Dictionary<Control,Font> dictFonts=new[] { (Control)form }.Concat(All(form)).ToDictionary(x => x,x => x.Font);
			form.Scale(new SizeF(factor,factor));
			foreach(KeyValuePair<Control,Font> pair in dictFonts) {
				pair.Key.Font=new Font(pair.Value.FontFamily,pair.Value.Size*factor,pair.Value.Style,pair.Value.Unit);
			}
		}
	}
}
