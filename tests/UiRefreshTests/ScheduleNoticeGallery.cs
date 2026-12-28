// READS-S2 (docs/port-notes/READS-S2.md, part F): pictures of the Appointments module on DocScreenshots' fictional practice while its day is on the way from the OpenPMS API, and when no answer comes, beside
// the day as it is (before), with the button of the schedule copy (schedule-copy.md; state "copy"), and of the Family module in the same states (READS-S3), at 100% and 150%. Opt-in: OPMS_SCHEDULE_NOTICE_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ScheduleNoticeGallery {
		public const string VARIABLE_FOLDER="OPMS_SCHEDULE_NOTICE_GALLERY";
		private const string TEXT_FAILED="The schedule cannot be shown now.\r\nThe OpenPMS API does not answer.\r\n\r\nOpen PMS keeps trying. The schedule shows here by itself as soon as it is there.";
		private const string TEXT_FAILED_FAMILY="The patient cannot be shown now.\r\nThe OpenPMS API does not answer.\r\n\r\nOpen PMS keeps trying. The patient shows here as soon as there is an answer.";

		[TestMethod]
		public void ScheduleNoticeGallery_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listSaved=new List<string>();
			List<string> listFailed=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US",false);
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							foreach((string state,ScreenLoadNoticeKind screenLoadNoticeKind,string text) in new[] { ("before",ScreenLoadNoticeKind.None,""),("loading",ScreenLoadNoticeKind.Loading,"Loading..."),
								("no-answer",ScreenLoadNoticeKind.Failed,TEXT_FAILED) })
							{
								if(screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {
									DocScreenshots.Save(folder,"schedule-copy-"+(int)Math.Round(scale*100),listSaved,listFailed,() => Draw(docSampleData,screenLoadNoticeKind,text,scale,isWithCopy:true));
								}
								DocScreenshots.Save(folder,"schedule-"+state+"-"+(int)Math.Round(scale*100),listSaved,listFailed,() => Draw(docSampleData,screenLoadNoticeKind,text,scale));
								string textFamily=screenLoadNoticeKind==ScreenLoadNoticeKind.Failed ? TEXT_FAILED_FAMILY : text;
								DocScreenshots.Save(folder,"family-"+state+"-"+(int)Math.Round(scale*100),listSaved,listFailed,() => DrawFamily(docSampleData,screenLoadNoticeKind,textFamily,scale));
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(15));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		private static Bitmap Draw(DocSampleData docSampleData,ScreenLoadNoticeKind screenLoadNoticeKind,string text,float scale,bool isWithCopy=false) {
			return DocScreenshots.DrawModule(EnumModuleType.Appointments,new ControlAppt(),control => {
				((ControlAppt)control).InitializeOnStartup();
				((ControlAppt)control).ModuleSelected(docSampleData.PatNumSelected);
				((ControlAppt)control).ModuleSelected(docSampleData.DateAppointments);
			},scale,control => {
				const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
				ControlApptPanel controlApptPanel=(ControlApptPanel)typeof(ControlAppt).GetField("contrApptPanel",FLAGS)!.GetValue(control)!;
				if(scale!=1f) {//as BlockoutGallery does: off screen its points are drawn at 96 dpi
					controlApptPanel.SizeFont=(float)typeof(ControlApptPanel).GetField("_sizeFont96",FLAGS)!.GetValue(controlApptPanel)!*scale;
				}
				typeof(ControlApptPanel).GetMethod("SetScrollByTime",FLAGS)!.Invoke(controlApptPanel,new object[] { TimeSpan.FromHours(9.5) });
				if(screenLoadNoticeKind!=ScreenLoadNoticeKind.None) {
					typeof(ControlAppt).GetMethod("PeriodNoticeShow",FLAGS)!.Invoke(control,new object[] { screenLoadNoticeKind,text });
				}
				if(isWithCopy) {
					typeof(ControlAppt).GetMethod("ScheduleCopyButtonShow",FLAGS)!.Invoke(control,new object[] { new ScheduleCopy { CopiedAt=DateTime.Today.AddHours(10).AddMinutes(42) },text });
				}
				DocScreenshots.Settle();
			});
		}

		private static Bitmap DrawFamily(DocSampleData docSampleData,ScreenLoadNoticeKind screenLoadNoticeKind,string text,float scale) {
			return DocScreenshots.DrawModule(EnumModuleType.Family,new ControlFamily(),control => {
				((ControlFamily)control).InitializeOnStartup();
				((ControlFamily)control).ModuleSelected(docSampleData.PatNumSelected);
			},scale,control => {
				if(screenLoadNoticeKind==ScreenLoadNoticeKind.None) {
					return;
				}
				const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;
				((ControlFamily)control).ModuleSelected(0);//nothing of the patient before, as when another is asked for
				typeof(ControlFamily).GetMethod("GetFamilyScreen",FLAGS)!.Invoke(control,null);
				typeof(ControlFamily).GetMethod("FamilyNoticeShow",FLAGS)!.Invoke(control,new object[] { screenLoadNoticeKind,text });
				DocScreenshots.Settle();
			});
		}
	}
}
