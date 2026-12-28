// FB-2b-1's gallery (docs/specs/fb2-blockouts-and-mounts.md, section 7; gallery G-FB-2b-1): the Appointments module on DocScreenshots'
// fictional practice with three blockouts, at 100% and 150%: the day, the pointer over a label band and a bottom edge, and the ghost of a
// blockout dragged to another time, to another operatory, refused (an operatory it already covers), resized, and in week view. The drag
// goes through the panel's own code (BlockoutGrab, BlockoutDragMove, GetBlockoutCursor, reached by reflection), as the mouse would drive it.
// Each "before" picture is the same moment today: the schedule at rest with the arrow, since today a press on a blockout only clears the
// appointment selection and the pointer does not change over it.
// READS-S2's states "notshown-day", "notshown-week" and "notshown-mixed" (docs/port-notes/READS-S2.md): the column of an operatory whose content is not shown to the user; before, it looks empty; mixed, with
// appointments of the user's own clinic in it. OPMS_FB2B_BLOCKOUT_GALLERY_STATES names the states to draw, comma separated.
// Opt-in: OPMS_FB2B_BLOCKOUT_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class BlockoutGallery {
		public const string VARIABLE_FOLDER="OPMS_FB2B_BLOCKOUT_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private class Sample {
			public DateTime Date;
			public long OpNumOne;
			public long OpNumHygOne;
			public long OpNumHygTwo;
			public Schedule Lunch=null!;
			public Schedule Meeting=null!;
		}

		[TestMethod]
		public void BlockoutGallery_At100And150() {
			//"resize": Lunch's bottom edge in Hygiene 1 dragged half an hour lower; "resize-overlap": the meeting's into Lunch, refused there.
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for FB-2b-1's pictures.");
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
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					Sample sample=InsertBlockouts(docSampleData.DateAppointments);
					FormOpenDental.PatNumCur=docSampleData.PatNumSelected;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(int)Math.Round(scale*100);
							string states=Environment.GetEnvironmentVariable(VARIABLE_FOLDER+"_STATES")??"day,hover-label,hover-bottom,drag-time,drag-op,drag-refused,resize,resize-overlap,week-drag,notshown-day,notshown-week,notshown-mixed";
							foreach(string state in states.Split(',')) {
								foreach(bool isAfter in new[] { false,true }) {
									string name="fb2b-appt-"+state+"-"+(isAfter ? "after" : "before")+suffix;
									DocScreenshots.Save(folder,name,listSaved,listFailed,() => Draw(docSampleData,sample,state,isAfter,scale));
								}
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
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"blockout-gallery-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
		}

		///<summary>Two blockout types (Lunch, and Staff meeting, which blocks scheduling) and two blockouts on the sample day: Lunch 12:00 to
		///13:00 in all three operatories, the meeting 11:00 to 12:00 in Hygiene 2.</summary>
		private static Sample InsertBlockouts(DateTime date) {
			long defNumLunch=Defs.Insert(new Def { Category=DefCat.BlockoutTypes,ItemOrder=90,ItemName="Lunch",ItemValue="",ItemColor=Color.FromArgb(255,224,178) });
			long defNumMeeting=Defs.Insert(new Def { Category=DefCat.BlockoutTypes,ItemOrder=91,ItemName="Staff meeting",ItemValue="NS",
				ItemColor=Color.FromArgb(207,216,240) });
			Cache.Refresh(InvalidType.Defs);
			List<Operatory> listOperatories=Operatories.GetDeepCopy(isShort:true);
			Sample sample=new Sample { Date=date,OpNumOne=listOperatories[0].OperatoryNum,OpNumHygOne=listOperatories[1].OperatoryNum,
				OpNumHygTwo=listOperatories[2].OperatoryNum };
			sample.Lunch=new Schedule { SchedDate=date,StartTime=TimeSpan.FromHours(12),StopTime=TimeSpan.FromHours(13),SchedType=ScheduleType.Blockout,
				BlockoutType=defNumLunch,Note="",Ops=new List<long> { sample.OpNumOne,sample.OpNumHygOne,sample.OpNumHygTwo } };
			sample.Meeting=new Schedule { SchedDate=date,StartTime=TimeSpan.FromHours(11),StopTime=TimeSpan.FromHours(12),SchedType=ScheduleType.Blockout,
				BlockoutType=defNumMeeting,Note="Monthly",Ops=new List<long> { sample.OpNumHygTwo } };
			Schedules.Insert(sample.Lunch,false,false);
			Schedules.Insert(sample.Meeting,false,false);
			return sample;
		}

		private static Bitmap Draw(DocSampleData docSampleData,Sample sample,string state,bool isAfter,float scale) {
			ControlApptPanel? controlApptPanel=null;
			Point? pointCursor=null;
			Point pointPanelInClient=Point.Empty;
			Cursor cursor=Cursors.Default;
			Bitmap bitmap=DocScreenshots.DrawModule(EnumModuleType.Appointments,new ControlAppt(),control => {
				ControlAppt controlAppt=(ControlAppt)control;
				controlAppt.InitializeOnStartup();
				controlAppt.ModuleSelected(docSampleData.PatNumSelected);
				controlAppt.ModuleSelected(docSampleData.DateAppointments);
				if(state.In("week-drag","notshown-week")) {
					Invoke(controlAppt,"SetWeeklyView",true,false);
				}
			},scale,control => {
				controlApptPanel=(ControlApptPanel)GetField(control,"contrApptPanel");
				Control panelClient=control.Parent!;//the host's client panel, which the picture draws
				Point pointScreenPanel=controlApptPanel.PointToScreen(Point.Empty);
				Point pointScreenClient=panelClient.PointToScreen(Point.Empty);
				pointPanelInClient=new Point(pointScreenPanel.X-pointScreenClient.X,pointScreenPanel.Y-pointScreenClient.Y);
				if(scale!=1f) {
					//The panel draws its text in points, which a screen at 150% draws at its dpi; off screen at 96 dpi, the same pixels come from the
					//point size times the scale (its line height then matches too: Font.Height of the scaled size).
					controlApptPanel.SizeFont=(float)GetField(controlApptPanel,"_sizeFont96")*scale;
				}
				Invoke(controlApptPanel,"SetScrollByTime",TimeSpan.FromHours(9.5));
				if(state.StartsWith("notshown-",StringComparison.Ordinal)) {
					if(state!="notshown-mixed") {
						System.Data.DataTable table=controlApptPanel.TableAppointments.Copy();
						foreach(System.Data.DataRow dataRow in table.Rows.Cast<System.Data.DataRow>().Where(x => x["Op"].ToString()==sample.OpNumHygTwo.ToString()).ToList()) {
							table.Rows.Remove(dataRow);
						}
						controlApptPanel.TableAppointments=table;
					}
					if(isAfter) {
						controlApptPanel.SetOpsNotShown(new[] { sample.OpNumHygTwo });
					}
				}
				controlApptPanel.Invalidate();
				DocScreenshots.Settle();
				(Point Grab,Point Target,bool IsDrag)? gesture=GetGesture(controlApptPanel,sample,state);
				if(gesture==null) {
					return;
				}
				pointCursor=gesture.Value.IsDrag ? gesture.Value.Target : gesture.Value.Grab;
				if(!isAfter) {
					return;//today: the schedule at rest, the arrow
				}
				if(!gesture.Value.IsDrag) {
					cursor=(Cursor)Invoke(controlApptPanel,"GetBlockoutCursor",gesture.Value.Grab)!;
					return;
				}
				SetField(controlApptPanel,"_pointMouseOrigin",gesture.Value.Grab);
				Invoke(controlApptPanel,"BlockoutGrab",gesture.Value.Grab);
				Invoke(controlApptPanel,"BlockoutDragMove",gesture.Value.Target);
				cursor=controlApptPanel.Cursor;
				controlApptPanel.Invalidate();
			});
			if(controlApptPanel!=null && pointCursor!=null) {
				Point pointInClient=pointPanelInClient;
				using Graphics g=Graphics.FromImage(bitmap);
				Size sizeCursor=new Size((int)Math.Round(32*scale),(int)Math.Round(32*scale));
				Point pointHotSpot=new Point((int)Math.Round(cursor.HotSpot.X*scale),(int)Math.Round(cursor.HotSpot.Y*scale));
				cursor.DrawStretched(g,new Rectangle(pointInClient.X+pointCursor.Value.X-pointHotSpot.X,pointInClient.Y+pointCursor.Value.Y-pointHotSpot.Y,
					sizeCursor.Width,sizeCursor.Height));
			}
			if(controlApptPanel!=null && isAfter) {
				Invoke(controlApptPanel,"BlockoutDragEnd");
			}
			return bitmap;
		}

		///<summary>Where the gesture of the state presses and where it ends, in coordinates of the panel; null for the day at rest.</summary>
		private static (Point Grab,Point Target,bool IsDrag)? GetGesture(ControlApptPanel controlApptPanel,Sample sample,string state) {
			float heightIncrement=(float)GetField(controlApptPanel,"_heightLine")*controlApptPanel.RowsPerIncr;
			float heightHour=heightIncrement*60f/controlApptPanel.MinPerIncr;
			switch(state) {
				case "hover-label":
					return (PointIn(controlApptPanel,sample.Lunch,sample.OpNumOne,0.5f,heightIncrement/2),Point.Empty,false);
				case "hover-bottom":
					return (PointIn(controlApptPanel,sample.Meeting,sample.OpNumHygTwo,0.5f,heightHour-2),Point.Empty,false);
				case "drag-time": {
					Point pointGrab=PointIn(controlApptPanel,sample.Lunch,sample.OpNumHygOne,0.5f,heightHour/2);
					return (pointGrab,new Point(pointGrab.X,pointGrab.Y+(int)Math.Round(heightHour/2)),true);
				}
				case "drag-op": {
					Point pointGrab=PointIn(controlApptPanel,sample.Meeting,sample.OpNumHygTwo,0.5f,heightHour/2);
					Point pointOp=PointIn(controlApptPanel,sample.Meeting,sample.OpNumHygOne,0.5f,heightHour/2,isOpOnly:true);
					return (pointGrab,new Point(pointOp.X,pointGrab.Y+(int)Math.Round(heightHour*2.5f)),true);
				}
				case "drag-refused": {
					Point pointGrab=PointIn(controlApptPanel,sample.Lunch,sample.OpNumHygTwo,0.5f,heightHour/2);
					Point pointOp=PointIn(controlApptPanel,sample.Lunch,sample.OpNumOne,0.5f,heightHour/2);
					return (pointGrab,new Point(pointOp.X,pointGrab.Y),true);
				}
				case "resize": {
					Point pointGrab=PointIn(controlApptPanel,sample.Lunch,sample.OpNumHygOne,0.5f,heightHour-2);
					return (pointGrab,new Point(pointGrab.X,pointGrab.Y+(int)Math.Round(heightHour/2)),true);
				}
				case "resize-overlap": {
					Point pointGrab=PointIn(controlApptPanel,sample.Meeting,sample.OpNumHygTwo,0.5f,heightHour-2);
					return (pointGrab,new Point(pointGrab.X,pointGrab.Y+(int)Math.Round(heightHour/2)),true);
				}
				case "week-drag": {
					Point pointGrab=PointIn(controlApptPanel,sample.Meeting,sample.OpNumHygTwo,0.5f,heightHour/2);
					Schedule scheduleThursday=sample.Meeting.Copy();
					scheduleThursday.SchedDate=sample.Date.AddDays(2);
					Point pointThursday=PointIn(controlApptPanel,scheduleThursday,sample.OpNumHygTwo,0.5f,heightHour/2);
					return (pointGrab,new Point(pointThursday.X,pointGrab.Y+(int)Math.Round(heightHour)),true);
				}
				default:
					return null;
			}
		}

		///<summary>A point on the blockout as drawn in the operatory: fractionX across it, offsetY below its top; in coordinates of the panel.
		///isOpOnly: the blockout is not in that operatory; the point is in that operatory's column at the blockout's time.</summary>
		private static Point PointIn(ControlApptPanel controlApptPanel,Schedule schedule,long opNum,float fractionX,float offsetY,bool isOpOnly=false) {
			Schedule scheduleHere=schedule;
			if(isOpOnly) {
				scheduleHere=schedule.Copy();
				scheduleHere.Ops=new List<long> { opNum };
			}
			RectangleF rectangleMain=((RectangleF?)Invoke(controlApptPanel,"GetBlockoutRectMain",scheduleHere,opNum))!.Value;
			float x=(float)Invoke(controlApptPanel,"TranslateXMainToContr",rectangleMain.X+rectangleMain.Width*fractionX)!;
			float y=(float)Invoke(controlApptPanel,"TranslateYMainToContr",rectangleMain.Y+offsetY)!;
			return new Point((int)Math.Round(x),(int)Math.Round(y));
		}

		private static object GetField(object target,string name) {
			for(Type? type=target.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField(name,FLAGS);
				if(fieldInfo!=null) {
					return fieldInfo.GetValue(target)!;
				}
			}
			throw new MissingFieldException(target.GetType().Name,name);
		}

		private static void SetField(object target,string name,object value) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS)??throw new MissingFieldException(target.GetType().Name,name);
			fieldInfo.SetValue(target,value);
		}

		private static object? Invoke(object target,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=target.GetType().GetMethods(FLAGS).Single(x => x.Name==name && x.GetParameters().Length==arrayArgs.Length);
			return methodInfo.Invoke(target,arrayArgs);
		}
	}
}
