// BUGS-APPTS (docs/port-notes/BUGS-APPTS.md, 40 and 41): Paste and Repeat of the Schedule window on a holiday, from a scratch database, by who is signed in and which clinic is chosen.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;
using Schedule=OpenPmsDentalBusiness.Schedule;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ScheduleHolidayTests {
		private const string MESSAGE="1 holidays exist in the destination date range. Holidays will not be replaced and must be done manually.";
		private static readonly string _dbName=ScratchDb.NewName();
		///<summary>Its Tuesday is a holiday of the practice, its Thursday one of the clinic South only.</summary>
		private static readonly DateTime _monday=DateTime.Today.AddDays(14-((int)DateTime.Today.DayOfWeek+6)%7);
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		private static long _clinicNumNorth;
		private static long _clinicNumSouth;
		///<summary>Limited to the clinic North.</summary>
		private static long _userNumNorth;
		private static long _scheduleNumLast;

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsScheduleHoliday").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,false);
			_clinicNumNorth=Crud.ClinicCrud.Insert(new Clinic { Description="North",Abbr="North",ItemOrder=0 });
			_clinicNumSouth=Crud.ClinicCrud.Insert(new Clinic { Description="South",Abbr="South",ItemOrder=1 });
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana",ItemOrder=1000 });
			_userNumNorth=Crud.UserodCrud.Insert(new Userod { UserName="ZScheduleNorth",ClinicIsRestricted=true,ClinicNum=_clinicNumNorth });
			Crud.UserClinicCrud.Insert(new UserClinic(_clinicNumNorth,_userNumNorth));
			Cache.Refresh(InvalidType.AllLocal);
			Crud.ScheduleCrud.Insert(new Schedule { SchedDate=_monday,SchedType=ScheduleType.Provider,ProvNum=_provNum,StartTime=TimeSpan.FromHours(8),StopTime=TimeSpan.FromHours(12),Note="" });
			Crud.ScheduleCrud.Insert(new Schedule { SchedDate=_monday.AddDays(1),SchedType=ScheduleType.Practice,Status=SchedStatus.Holiday,Note="Founders' Day" });
			_scheduleNumLast=Crud.ScheduleCrud.Insert(new Schedule { SchedDate=_monday.AddDays(3),SchedType=ScheduleType.Practice,Status=SchedStatus.Holiday,Note="Founders of South",ClinicNum=_clinicNumSouth });
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		///<summary>Monday, copied and put on another day by Paste (repeat 0) or Repeat. Returns the days that got hours, and whether the holiday was named; the hours go again.</summary>
		private static string CopyMonday(bool isLimitedUser,long clinicNum,int dayTo,int repeat=0,bool isWithClinicNotes=true) {
			ScratchDb.Connect(_dbName);
			Security.CurUser=isLimitedUser ? Userods.GetUser(_userNumNorth) : Userods.GetFirstOrDefault(x => !x.IsHidden && x.UserNum!=_userNumNorth);
			Clinics.SetClinicNumT(clinicNum);
			string added="ScheduleNum>"+_scheduleNumLast;
			try {
				List<string> listMessages=WindowRig.Run(() => {
					using FormSchedule formSchedule=new FormSchedule();
					Assert.AreNotEqual(IntPtr.Zero,formSchedule.Handle);
					WindowRig.Call(formSchedule,"FormSchedule_Load");
					WindowRig.Get<ComboBoxClinicPicker>(formSchedule,"comboClinic").ClinicNumSelected=clinicNum;//by itself only once the window is shown
					WindowRig.Call(formSchedule,"comboClinic_SelectionChangeCommitted");
					WindowRig.Get<Control>(formSchedule,"textDateFrom").Text=_monday.AddDays(-1).ToShortDateString();
					WindowRig.Get<Control>(formSchedule,"textDateTo").Text=_monday.AddDays(5).ToShortDateString();
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSchedule,"checkReplace").Checked=false;
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSchedule,"checkWarnProvOverlap").Checked=false;
					WindowRig.Get<OpenPmsDental.UI.CheckBox>(formSchedule,"checkClinicNotes").Checked=isWithClinicNotes;
					OpenPmsDental.UI.ListBox listBoxProvs=WindowRig.Get<OpenPmsDental.UI.ListBox>(formSchedule,"listBoxProvs");
					listBoxProvs.ClearSelected();
					for(int i=0;i<listBoxProvs.Items.Count;i++) {
						listBoxProvs.SetSelected(i,((Provider)listBoxProvs.Items.GetObjectAt(i)).ProvNum==_provNum);
					}
					WindowRig.Call(formSchedule,"butRefresh_Click");
					GridOD grid=WindowRig.Get<GridOD>(formSchedule,"gridMain");
					Assert.AreEqual(1,grid.ListGridRows.Count,"the week");
					StringAssert.Contains(grid.ListGridRows[0].Cells[0].Text,"DocS 8:00");
					grid.SetSelected(new Point(0,0));
					WindowRig.Call(formSchedule,"butCopyDay_Click");
					grid.SetSelected(new Point(dayTo,0));
					if(repeat>0) {
						WindowRig.Get<Control>(formSchedule,"textRepeat").Text=repeat.ToString();
					}
					WindowRig.Call(formSchedule,repeat>0 ? "butRepeat_Click" : "butPaste_Click");
				});
				string days=string.Join(",",Crud.ScheduleCrud.SelectMany("SELECT * FROM schedule WHERE "+added).Select(x => x.SchedDate.DayOfWeek.ToString()).Distinct());
				return (days=="" ? "nothing" : days)+string.Concat(listMessages.Select(x => x.Contains(MESSAGE) ? ", said" : ", "+x));
			}
			finally {
				DataCore.NonQ("DELETE FROM schedule WHERE "+added);
				Clinics.SetClinicNumT(0);
			}
		}

		///<summary>A user limited to clinics has the practice in no list, and its holiday counts for them too. That of a clinic which is not chosen, or whose notes are not shown, counts for nobody.</summary>
		[TestMethod]
		public void PasteAndRepeat_LeaveAHolidayOfThePracticeAlone_ForEveryUser() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			List<string> listFound=new List<string>();
			List<string> listExpected=new List<string>();
			void Try(string words,string expected,string found) {
				listExpected.Add(words+": "+expected);
				listFound.Add(words+": "+found);
			}
			foreach((string words,bool isLimitedUser,long clinicNum) in new[] { ("All clinics",false,0L),("North",false,_clinicNumNorth),("North, limited user",true,_clinicNumNorth) }) {
				Try(words+", Paste","nothing, said",CopyMonday(isLimitedUser,clinicNum,dayTo:1));
				Try(words+", Repeat","Wednesday, said",CopyMonday(isLimitedUser,clinicNum,dayTo:1,repeat:2));
				Try(words+", South's holiday, clinic notes not shown","Thursday",CopyMonday(isLimitedUser,clinicNum,dayTo:3,isWithClinicNotes:false));
				Try(words+", South's holiday",clinicNum==0 ? "nothing, said" : "Thursday",CopyMonday(isLimitedUser,clinicNum,dayTo:3));
			}
			Assert.AreEqual(string.Join("\n",listExpected),string.Join("\n",listFound));
		}
	}
}
