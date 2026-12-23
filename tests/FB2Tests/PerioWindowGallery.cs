// FB-2d-1 part B (docs/specs/fb2d-windows-beside-the-program.md, 3.1): the whole Perio Chart window, as it opens full screen, with a fictional
// patient's exam on the scratch database (Fb2Db). The window's own Load runs (its exam list, settings and the chart grown to fill it), then
// the window is drawn off screen at a maximised size; it is never shown. Opt-in: OPMS_PERIO_WINDOW_GALLERY names the folder. Synthetic data
// only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class PerioWindowGallery {
		public const string VARIABLE="OPMS_PERIO_WINDOW_GALLERY";

		[TestMethod]
		public void Gallery_PerioWindow_FullScreen() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE+" names the folder for the pictures.");
			}
			Fb2Db.Begin();
			Fb2Db.LogInWith(EnumPermType.PerioEdit,EnumPermType.PerioEditCopy);
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Perio");
			long perioExamNum=PerioExams.Insert(new PerioExam { PatNum=patient.PatNum,ExamDate=DateTime.Today,DateTMeasureEdit=DateTime.Today });
			int[] arrayDepths={ 2,3,2,3,4,3,5,6,4,3,2,3 };
			for(int intTooth=2;intTooth<=31;intTooth++) {
				if(intTooth==16 || intTooth==17) {
					continue;//third molars: not charted
				}
				int depth=arrayDepths[intTooth%arrayDepths.Length];
				Insert(perioExamNum,PerioSequenceType.Probing,intTooth,depth,2,depth==6 ? 11 : 3,3,2,depth);
				Insert(perioExamNum,PerioSequenceType.GingMargin,intTooth,1,0,1,0,1,0);
				if(intTooth%5==0) {
					Insert(perioExamNum,PerioSequenceType.BleedSupPlaqCalc,intTooth,1,0,0,0,0,1);
				}
			}
			Directory.CreateDirectory(folder!);
			//The last one with the note of a save that made a new exam (BUGS-CHART), which is not there otherwise.
			foreach((Size size,string suffix) in new[] { (new Size(1920,1040),"1920x1040"),(new Size(1366,728),"1366x728"),(new Size(1366,728),"1366x728-saved-as-new") }) {
				FormOpenDental.PatNumCur=patient.PatNum;
				using FormPerio formPerio=new FormPerio(patient,new List<Procedure>());
				formPerio.StartPosition=FormStartPosition.Manual;
				formPerio.ShowInTaskbar=false;
				formPerio.Opacity=0;//shown so its own Load runs and its handles exist, but never seen
				formPerio.Show();
				Application.DoEvents();
				if(suffix.EndsWith("saved-as-new",StringComparison.Ordinal)) {
					((Control)typeof(FormPerio).GetField("labelSavedAsNew",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formPerio)!).Visible=true;
				}
				formPerio.WindowState=FormWindowState.Normal;//drawn at the size a maximised window has
				formPerio.Size=size;
				formPerio.PerformLayout();
				Application.DoEvents();
				using Bitmap bitmap=new Bitmap(size.Width,size.Height);
				formPerio.DrawToBitmap(bitmap,new Rectangle(Point.Empty,size));
				Control panelClient=formPerio.PanelClient??(Control)formPerio;//FormODBase draws its own frame; the client panel is drawn over it
				Point pointClient=panelClient==formPerio ? Point.Empty
					: formPerio.PointToClient(panelClient.PointToScreen(Point.Empty))+new Size(formPerio.Width-formPerio.ClientSize.Width,0)/2;
				using(Bitmap bitmapClient=new Bitmap(panelClient.Width,panelClient.Height)) {
					panelClient.DrawToBitmap(bitmapClient,new Rectangle(Point.Empty,panelClient.Size));
					using Graphics graphics=Graphics.FromImage(bitmap);
					graphics.DrawImage(bitmapClient,pointClient);
				}
				bitmap.Save(Path.Combine(folder!,"fb2d-perio-window-"+suffix+".png"),ImageFormat.Png);
			}
		}

		private static void Insert(long perioExamNum,PerioSequenceType perioSequenceType,int intTooth,int mb,int b,int db,int ml,int l,int dl) {
			OpenPmsDentalBusiness.Crud.PerioMeasureCrud.Insert(new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=perioSequenceType,
				IntTooth=intTooth,ToothValue=-1,MBvalue=mb,Bvalue=b,DBvalue=db,MLvalue=ml,Lvalue=l,DLvalue=dl });
		}
	}
}
