// Routine maintenance round 2 (docs/specs/routine-maintenance-2.md): work-day due dates, Yes/No results, corrective actions and step pictures,
// without a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace MaintenanceTests {
	[TestClass]
	public class Maint2Tests {
		///<summary>Monday to Friday, no schedules, no holidays.</summary>
		private static readonly MaintWorkCalendar _calendarWeek=MaintWorkCalendar.FromWeekdays(MaintWorkCalendar.WEEKDAYS_DEFAULT);

		[TestInitialize]
		public void TestInitialize() {
			TestDb.SetCultureUs();
		}

		private static MaintItem Interval(DateTime dateAnchor,int count,EnumMaintIntervalUnit intervalUnit) {
			return new MaintItem { ItemName="Spore test",ScheduleType=EnumMaintScheduleType.Interval,IntervalCount=count,IntervalUnit=intervalUnit,
				DateAnchor=dateAnchor,LeadDays=7 };
		}

		private static MaintItem After(DateTime dateAnchor,int count,EnumMaintIntervalUnit intervalUnit) {
			MaintItem maintItem=Interval(dateAnchor,count,intervalUnit);
			maintItem.ScheduleType=EnumMaintScheduleType.AfterCompletion;
			return maintItem;
		}

		private static List<MaintRecord> Done(DateTime dateDone,DateTime dateDue) {
			return new List<MaintRecord> { new MaintRecord { MaintItemNum=1,DateDone=dateDone,DateDue=dateDue } };
		}

		private static DateTime D(int month,int day,int year=2026) {
			return new DateTime(year,month,day);
		}

		#region Work days
		[TestMethod]
		public void Calendar_WeekdaySetting_HolidaysAndScheduledDays() {
			Assert.IsTrue(_calendarWeek.IsWorkDay(D(11,2)),"Monday.");
			Assert.IsFalse(_calendarWeek.IsWorkDay(D(11,7)),"Saturday.");
			Assert.IsFalse(_calendarWeek.IsWorkDay(D(11,8)),"Sunday.");
			MaintWorkCalendar calendarHoliday=new MaintWorkCalendar(null,new[] { D(11,26) },MaintWorkCalendar.WEEKDAYS_DEFAULT);
			Assert.IsFalse(calendarHoliday.IsWorkDay(D(11,26)),"A practice holiday is never a work day.");
			//Between the first and the last scheduled day, a day is a work day when someone is scheduled; outside, the weekday setting.
			MaintWorkCalendar calendarScheduled=new MaintWorkCalendar(new[] { D(11,2),D(11,3),D(11,5),D(11,7) },new[] { D(11,3) },
				MaintWorkCalendar.WEEKDAYS_DEFAULT);
			Assert.IsTrue(calendarScheduled.IsWorkDay(D(11,2)));
			Assert.IsFalse(calendarScheduled.IsWorkDay(D(11,3)),"Scheduled, but a holiday.");
			Assert.IsFalse(calendarScheduled.IsWorkDay(D(11,4)),"A Wednesday nobody is scheduled.");
			Assert.IsTrue(calendarScheduled.IsWorkDay(D(11,7)),"A Saturday someone is scheduled.");
			Assert.IsTrue(calendarScheduled.IsWorkDay(D(11,9)),"After the last scheduled day: Monday by the setting.");
			Assert.IsFalse(calendarScheduled.IsWorkDay(D(11,14)),"After the last scheduled day: Saturday by the setting.");
			Assert.IsTrue(calendarScheduled.IsWorkDay(D(10,30)),"Before the first scheduled day: Friday by the setting.");
		}

		[TestMethod]
		public void Calendar_WeekdaySetting_ParsesOnlyAValidMask() {
			Assert.AreEqual(126,MaintWorkCalendar.ParseWeekdays("126"));
			foreach(string value in new[] { null,"","0","128","200","-2","abc"," 1 2" }) {
				Assert.AreEqual(MaintWorkCalendar.WEEKDAYS_DEFAULT,MaintWorkCalendar.ParseWeekdays(value),value??"(null)");
			}
			Assert.AreEqual("62",MaintWorkCalendar.FormatWeekdays(62));
			Assert.AreEqual(MaintWorkCalendar.WEEKDAYS_DEFAULT,MaintWorkCalendar.FromWeekdays(0).Weekdays,"An empty mask is the default.");
		}

		[TestMethod]
		public void Interval_ASaturdayIsDueOnFriday_AndDoingItThenClosesIt() {
			MaintItem maintItem=Interval(D(12,12),1,EnumMaintIntervalUnit.Months);
			Assert.AreEqual(D(12,12),MaintSchedules.GetDueDate(maintItem,new List<MaintRecord>()),"Without a calendar, as the schedule gives it.");
			Assert.AreEqual(D(12,11),MaintSchedules.GetDueDate(maintItem,new List<MaintRecord>(),_calendarWeek),"The anchor moves too.");
			//Done on the Friday it was due: the next is January's occurrence (a Tuesday), not Friday again.
			Assert.AreEqual(D(1,12,2027),MaintSchedules.GetDueDate(maintItem,Done(D(12,11),D(12,11)),_calendarWeek));
			Assert.AreEqual("(moved from Sat 12/12/2026)",MaintSchedules.GetMovedText(maintItem,new List<MaintRecord>(),D(12,11),_calendarWeek));
			Assert.AreEqual("",MaintSchedules.GetMovedText(maintItem,Done(D(12,11),D(12,11)),D(1,12,2027),_calendarWeek),"Not moved.");
		}

		[TestMethod]
		public void Interval_AMondayHolidayMovesToTheFridayBefore() {
			MaintWorkCalendar calendar=new MaintWorkCalendar(null,new[] { D(11,30) },MaintWorkCalendar.WEEKDAYS_DEFAULT);
			Assert.AreEqual(D(11,27),MaintSchedules.GetDueDate(Interval(D(11,30),1,EnumMaintIntervalUnit.Months),new List<MaintRecord>(),calendar));
		}

		[TestMethod]
		public void Interval_Daily_SkipsTheWeekend_WhoseDaysMoveOntoACoveredFriday() {
			MaintItem maintItem=Interval(D(11,2),1,EnumMaintIntervalUnit.Days);
			Assert.AreEqual(D(11,9),MaintSchedules.GetDueDate(maintItem,Done(D(11,6),D(11,6)),_calendarWeek),
				"Saturday and Sunday move onto Friday, which is done: Monday is next.");
			Assert.AreEqual(D(11,7),MaintSchedules.GetDueDate(maintItem,Done(D(11,6),D(11,6))),"Without a calendar, Saturday.");
		}

		[TestMethod]
		public void Interval_Weekly_EachOccurrenceMoves_CountedFromTheAnchor() {
			MaintItem maintItem=Interval(D(11,7),1,EnumMaintIntervalUnit.Weeks);
			Assert.AreEqual(D(11,6),MaintSchedules.GetDueDate(maintItem,new List<MaintRecord>(),_calendarWeek));
			Assert.AreEqual(D(11,13),MaintSchedules.GetDueDate(maintItem,Done(D(11,6),D(11,6)),_calendarWeek),
				"The next occurrence is still Saturday the 14th (from the anchor), moved to Friday.");
		}

		[TestMethod]
		public void Interval_MonthEnds_AndFebruary29_MoveToo() {
			MaintItem maintItem=Interval(D(1,31,2027),1,EnumMaintIntervalUnit.Months);
			Assert.AreEqual(D(1,29,2027),MaintSchedules.GetDueDate(maintItem,new List<MaintRecord>(),_calendarWeek),"Sunday the 31st.");
			Assert.AreEqual(D(2,26,2027),MaintSchedules.GetDueDate(maintItem,Done(D(1,29,2027),D(1,29,2027)),_calendarWeek),
				"February 28 2027 is a Sunday.");
			MaintItem maintItemYearly=Interval(D(2,29,2028),1,EnumMaintIntervalUnit.Years);
			Assert.AreEqual(D(2,29,2028),MaintSchedules.GetDueDate(maintItemYearly,new List<MaintRecord>(),_calendarWeek),"A Tuesday stays.");
			Assert.AreEqual(D(2,28,2029),MaintSchedules.GetDueDate(maintItemYearly,Done(D(2,29,2028),D(2,29,2028)),_calendarWeek),
				"The schedule gives February 28 2029, a Wednesday.");
		}

		[TestMethod]
		public void AfterCompletion_MovesBack_OrForwardWhenTheDayBeforeIsTheDayItWasDone() {
			Assert.AreEqual(D(11,9),MaintSchedules.GetDueDate(After(D(11,2),1,EnumMaintIntervalUnit.Days),Done(D(11,6),D(11,6)),_calendarWeek),
				"Friday plus a day is Saturday; Friday is the day it was done, so Monday.");
			Assert.AreEqual(D(11,11),MaintSchedules.GetDueDate(After(D(11,2),1,EnumMaintIntervalUnit.Weeks),Done(D(11,4),D(11,4)),_calendarWeek));
			MaintWorkCalendar calendar=new MaintWorkCalendar(null,new[] { D(11,16) },MaintWorkCalendar.WEEKDAYS_DEFAULT);
			Assert.AreEqual(D(11,13),MaintSchedules.GetDueDate(After(D(11,2),2,EnumMaintIntervalUnit.Weeks),Done(D(11,2),D(11,2)),calendar),
				"A Monday holiday moves back to Friday.");
			Assert.AreEqual(D(11,6),MaintSchedules.GetDueDate(After(D(11,7),1,EnumMaintIntervalUnit.Days),new List<MaintRecord>(),_calendarWeek),
				"Never done: the anchor, moved.");
		}

		[TestMethod]
		public void Weekdays_ACheckedDayThatIsNotAWorkDayIsSkipped() {
			MaintItem maintItem=new MaintItem { ItemName="Waterline",ScheduleType=EnumMaintScheduleType.Weekdays,DateAnchor=D(11,2),
				Weekdays=MaintSchedules.GetWeekdayBit(DayOfWeek.Monday)|MaintSchedules.GetWeekdayBit(DayOfWeek.Wednesday)
					|MaintSchedules.GetWeekdayBit(DayOfWeek.Saturday) };
			Assert.AreEqual(D(11,2),MaintSchedules.GetDueDate(maintItem,new List<MaintRecord>(),_calendarWeek));
			Assert.AreEqual(D(11,9),MaintSchedules.GetDueDate(maintItem,Done(D(11,4),D(11,4)),_calendarWeek),"Saturday is skipped, not moved.");
			Assert.AreEqual(D(11,7),MaintSchedules.GetDueDate(maintItem,Done(D(11,4),D(11,4))),"Without a calendar, Saturday.");
			MaintWorkCalendar calendarSaturday=new MaintWorkCalendar(new[] { D(11,2),D(11,7) },null,MaintWorkCalendar.WEEKDAYS_DEFAULT);
			Assert.AreEqual(D(11,7),MaintSchedules.GetDueDate(maintItem,Done(D(11,4),D(11,4)),calendarSaturday),"A Saturday someone works is due.");
		}

		[TestMethod]
		public void NoWorkDayWithinTheBounds_KeepsTheScheduleDate_AndTheBoardSaysSo() {
			//Only Mondays are work days, and every Monday of November and December is a holiday.
			List<DateTime> listHolidays=new List<DateTime>();
			for(DateTime date=D(10,26);date<=D(1,4,2027);date=date.AddDays(7)) {
				listHolidays.Add(date);
			}
			MaintWorkCalendar calendar=new MaintWorkCalendar(null,listHolidays,MaintSchedules.GetWeekdayBit(DayOfWeek.Monday));
			MaintItem maintItem=Interval(D(12,12),1,EnumMaintIntervalUnit.Months);
			maintItem.MaintItemNum=1;
			Assert.AreEqual(DateTime.MinValue,calendar.GetWorkDayOnOrBefore(D(12,12)));
			Assert.AreEqual(D(12,12),MaintSchedules.GetDueDate(maintItem,new List<MaintRecord>(),calendar));
			Assert.AreEqual("(no work day found)",MaintSchedules.GetMovedText(maintItem,new List<MaintRecord>(),D(12,12),calendar));
			MaintBoardRow row=MaintBoard.GetRows(new List<MaintItem> { maintItem },new List<MaintRecord>(),D(12,1),calendar).Single();
			Assert.IsTrue(row.IsNoWorkDay);
			Assert.IsFalse(MaintBoard.GetRows(new List<MaintItem> { maintItem },new List<MaintRecord>(),D(12,1),_calendarWeek).Single().IsNoWorkDay);
		}

		[TestMethod]
		public void BoardAndAlerts_UseTheMovedDate() {
			MaintItem maintItem=Interval(D(12,12),1,EnumMaintIntervalUnit.Months);
			maintItem.MaintItemNum=5;
			Dictionary<long,DateTime> dictDue=MaintAlerts.GetDueDates(new List<MaintItem> { maintItem },new List<MaintRecord>(),_calendarWeek);
			Assert.AreEqual(D(12,11),dictDue[5]);
			MaintBoardRow row=MaintBoard.GetRows(new List<MaintItem> { maintItem },new List<MaintRecord>(),D(12,11),_calendarWeek).Single();
			Assert.AreEqual(D(12,11),row.DateDue);
			Assert.AreEqual(EnumMaintStatus.DueSoon,row.Status,"Due today, on the Friday.");
			Assert.AreEqual(D(12,12),MaintAlerts.GetDueDates(new List<MaintItem> { maintItem },new List<MaintRecord>())[5],"Without a calendar, as before.");
		}

		[TestMethod]
		public void WorkDaysAudit_NamesTheWeekdaysInEnglish() {
			Assert.AreEqual("Maintenance work days changed: Mon, Tue, Wed, Thu, Fri to Mon, Tue, Wed, Thu, Fri, Sat",
				MaintAudit.GetTextWorkDaysChanged(62,126));
			TestDb.RunInCulture("de-DE",() => Assert.AreEqual("Sun, Sat",MaintAudit.GetWeekdaysLogText(65)));
			Assert.AreEqual("(none)",MaintAudit.GetWeekdaysLogText(0));
		}
		#endregion Work days

		#region Yes/No
		private static MaintField YesNo(EnumMaintFailingAnswer failingAnswer,bool isRequired=false) {
			return new MaintField { MaintFieldNum=61,FieldName="Indicator turned",FieldType=EnumMaintFieldType.YesNo,FailingAnswer=failingAnswer,
				IsRequired=isRequired,Unit="" };
		}

		[TestMethod]
		public void YesNo_IsOfferedAfterPassFail_AndStoredAsOneOrZero() {
			CollectionAssert.AreEqual(new[] { EnumMaintFieldType.PassFail,EnumMaintFieldType.YesNo,EnumMaintFieldType.Number,EnumMaintFieldType.Text,
				EnumMaintFieldType.Date,EnumMaintFieldType.Attachment },MaintValues.GetFieldTypesForSetup());
			Assert.AreEqual(6,(int)EnumMaintFieldType.YesNo,"5 stays ChecklistStep.");
			Assert.IsTrue(MaintValues.IsValidForType(EnumMaintFieldType.YesNo,"1"));
			Assert.IsTrue(MaintValues.IsValidForType(EnumMaintFieldType.YesNo,"0"));
			Assert.IsFalse(MaintValues.IsValidForType(EnumMaintFieldType.YesNo,"yes"));
			Assert.AreEqual("Yes",MaintValues.GetDisplayText(EnumMaintFieldType.YesNo,"1",""));
			Assert.AreEqual("No",MaintValues.GetDisplayText(EnumMaintFieldType.YesNo,"0",""));
			Assert.AreEqual("yes",MaintCorrections.GetLogText(EnumMaintFieldType.YesNo,"1",""));
			Assert.AreEqual("no",MaintCorrections.GetLogText(EnumMaintFieldType.YesNo,"0",""));
		}

		[TestMethod]
		public void YesNo_TheFailingAnswerIsFlagged_BlankNever() {
			Assert.IsTrue(MaintValues.IsFlagged(YesNo(EnumMaintFailingAnswer.No),"0"));
			Assert.IsFalse(MaintValues.IsFlagged(YesNo(EnumMaintFailingAnswer.No),"1"));
			Assert.IsTrue(MaintValues.IsFlagged(YesNo(EnumMaintFailingAnswer.Yes),"1"));
			Assert.IsFalse(MaintValues.IsFlagged(YesNo(EnumMaintFailingAnswer.Yes),"0"));
			Assert.IsFalse(MaintValues.IsFlagged(YesNo(EnumMaintFailingAnswer.None),"0"));
			Assert.IsFalse(MaintValues.IsFlagged(YesNo(EnumMaintFailingAnswer.None),"1"));
			Assert.IsFalse(MaintValues.IsFlagged(YesNo(EnumMaintFailingAnswer.No),""),"Blank is not answered.");
			Assert.IsTrue(MaintValues.CreateFieldValue(YesNo(EnumMaintFailingAnswer.No),"0").IsFlagged);
			Assert.IsNotNull(MaintValues.GetValueError(YesNo(EnumMaintFailingAnswer.No,isRequired:true),""),"A required Yes/No must be answered.");
			Assert.IsNull(MaintValues.GetValueError(YesNo(EnumMaintFailingAnswer.No),""),"An optional one may be blank.");
		}

		[TestMethod]
		public void YesNo_Setup_TheFailingAnswerOnlyForYesNo() {
			MaintField maintFieldPassFail=new MaintField { FieldName="Spore test",FieldType=EnumMaintFieldType.PassFail,FailingAnswer=EnumMaintFailingAnswer.Yes };
			MaintValues.ClearUnusedSettings(maintFieldPassFail);
			Assert.AreEqual(EnumMaintFailingAnswer.No,maintFieldPassFail.FailingAnswer,"Stored as 0 for other types.");
			MaintField maintFieldYesNo=YesNo(EnumMaintFailingAnswer.None);
			MaintValues.ClearUnusedSettings(maintFieldYesNo);
			Assert.AreEqual(EnumMaintFailingAnswer.None,maintFieldYesNo.FailingAnswer);
			Assert.IsNull(MaintValues.GetFieldError(maintFieldYesNo));
			Assert.IsNotNull(MaintValues.GetFieldError(YesNo((EnumMaintFailingAnswer)7)));
			Assert.AreEqual("fails on No",MaintValues.GetFailingAnswerText(EnumMaintFailingAnswer.No));
			Assert.AreEqual("fails on Yes",MaintValues.GetFailingAnswerText(EnumMaintFailingAnswer.Yes));
			Assert.AreEqual("records only",MaintValues.GetFailingAnswerText(EnumMaintFailingAnswer.None));
		}

		[TestMethod]
		public void YesNo_Correction_FlagsAgainstTheCurrentField_ADeletedFieldNever() {
			MaintRecordValue maintRecordValueOld=new MaintRecordValue { MaintRecordValueNum=1,MaintFieldNum=61,FieldType=EnumMaintFieldType.YesNo,
				Label="Indicator turned",ValueText="1",Unit="" };
			Assert.IsTrue(MaintCorrections.GetFlag(maintRecordValueOld,"0",YesNo(EnumMaintFailingAnswer.No)));
			Assert.IsFalse(MaintCorrections.GetFlag(maintRecordValueOld,"0",null),"Its failing answer is no longer known.");
			Assert.AreEqual("Indicator turned: 'yes' to 'no'",MaintCorrections.DescribeValueChange(maintRecordValueOld,"0"));
		}
		#endregion Yes/No

		#region Corrective actions
		[TestMethod]
		public void CorrectiveActions_RequiredExactlyWhenACheckFailed() {
			Assert.IsNotNull(MaintValues.GetCorrectiveActionsError(true,""));
			Assert.IsNotNull(MaintValues.GetCorrectiveActionsError(true,"  \r\n "));
			Assert.IsNull(MaintValues.GetCorrectiveActionsError(true,"Re-ran the cycle"));
			Assert.IsNull(MaintValues.GetCorrectiveActionsError(false,""));
			Assert.AreEqual("Re-ran the cycle",MaintValues.GetCorrectiveActionsToSave(true," Re-ran the cycle "));
			Assert.AreEqual("",MaintValues.GetCorrectiveActionsToSave(false,"Typed while a check failed"),"Not kept once no check fails.");
		}

		[TestMethod]
		public void CorrectiveActions_InTheAuditTrail_AndTheHistory() {
			MaintItem maintItem=new MaintItem { ItemName="Autoclave" };
			MaintRecord maintRecord=new MaintRecord { DateDone=D(11,2),DateDue=D(11,1),IsFlagged=true,CorrectiveActions="Re-ran the cycle" };
			Assert.AreEqual("Maintenance recorded: Autoclave, done 2026-11-02, due 2026-11-01, flagged, corrective actions recorded",
				MaintAudit.GetTextRecorded(maintItem,maintRecord));
			List<MaintRecordValue> listValues=new List<MaintRecordValue> {
				new MaintRecordValue { FieldType=EnumMaintFieldType.ChecklistStep,Label="Load",ValueText="1" },
				new MaintRecordValue { FieldType=EnumMaintFieldType.YesNo,Label="Indicator turned",ValueText="0",IsFlagged=true },
				new MaintRecordValue { FieldType=EnumMaintFieldType.Text,Label="Operator note",ValueText="" },
			};
			Assert.AreEqual("Indicator turned: No; Corrective actions: Re-ran the cycle",MaintValues.GetResultsText(listValues,"Re-ran the cycle"));
			Assert.AreEqual("Indicator turned: No",MaintValues.GetResultsText(listValues,""));
		}

		private static MaintRecord StoredFlagged(string correctiveActions) {
			return new MaintRecord { MaintRecordNum=7,MaintItemNum=3,DateDone=D(11,2),DateDue=D(11,1),UserNum=TestDb.USER_ASSISTANT_A,Note="",
				IsFlagged=true,CorrectiveActions=correctiveActions };
		}

		private static List<MaintRecordValue> StoredValues() {
			return new List<MaintRecordValue> {
				new MaintRecordValue { MaintRecordValueNum=101,MaintRecordNum=7,MaintFieldNum=61,FieldType=EnumMaintFieldType.YesNo,Label="Indicator turned",
					ValueText="0",IsFlagged=true,Unit="" },
			};
		}

		[TestMethod]
		public void CorrectiveActions_Correction_RequiredWhileFlagged_ChangedAndLogged() {
			List<MaintField> listFields=new List<MaintField> { YesNo(EnumMaintFailingAnswer.No) };
			List<MaintRecordValue> listStored=StoredValues();
			MaintCorrections.CorrectionPlan planBlank=MaintCorrections.GetPlan(StoredFlagged(""),listStored,"","",listStored.Select(x => x.Copy()).ToList(),
				listFields);
			StringAssert.Contains(planBlank.Error,"corrective actions");
			MaintCorrections.CorrectionPlan planOnly=MaintCorrections.GetPlan(StoredFlagged("Re-ran"),listStored,"","Re-ran the cycle twice",
				listStored.Select(x => x.Copy()).ToList(),listFields);
			Assert.IsNull(planOnly.Error);
			Assert.IsTrue(planOnly.IsChanging,"Only the corrective actions change.");
			CollectionAssert.AreEqual(new[] { "corrective actions: 'Re-ran' to 'Re-ran the cycle twice'" },planOnly.ListChanges);
			Assert.AreEqual("Re-ran the cycle twice",planOnly.MaintRecord.CorrectiveActions);
			//The answer corrected to Yes: no check fails any more, so they may be emptied; the text already recorded is kept unless emptied.
			List<MaintRecordValue> listYes=listStored.Select(x => x.Copy()).ToList();
			listYes[0].ValueText="1";
			MaintCorrections.CorrectionPlan planPass=MaintCorrections.GetPlan(StoredFlagged("Re-ran"),listStored,"","Re-ran",listYes,listFields);
			Assert.IsNull(planPass.Error);
			Assert.IsFalse(planPass.MaintRecord.IsFlagged);
			Assert.AreEqual("Re-ran",planPass.MaintRecord.CorrectiveActions);
			Assert.IsFalse(planPass.IsCorrectiveActionsChanged);
			//The five-argument GetPlan keeps the stored corrective actions.
			Assert.IsFalse(MaintCorrections.GetPlan(StoredFlagged("Re-ran"),listStored,"",listStored.Select(x => x.Copy()).ToList(),listFields).IsChanging);
		}
		#endregion Corrective actions

		#region Step pictures
		private static byte[] PngBytes() {
			using Bitmap bitmap=new Bitmap(40,10);
			for(int x=0;x<40;x++) {
				for(int y=0;y<10;y++) {
					bitmap.SetPixel(x,y,Color.FromArgb(255,x*6,0,255-x*6));
				}
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		[TestMethod]
		public void Picture_TypeSizeAndContent_AreChecked() {
			Assert.IsNull(MaintAttachments.GetPictureFileError(@"C:\pictures\gradient.PNG",1000));
			foreach(string extension in new[] { ".jpg",".jpeg",".png",".bmp",".gif" }) {
				Assert.IsNull(MaintAttachments.GetPictureFileError("gradient"+extension,1000),extension);
			}
			Assert.IsNotNull(MaintAttachments.GetPictureFileError("gradient.exe",1000));
			Assert.IsNotNull(MaintAttachments.GetPictureFileError("gradient.svg",1000));
			Assert.IsNotNull(MaintAttachments.GetPictureFileError("gradient",1000));
			Assert.IsNotNull(MaintAttachments.GetPictureFileError("gradient.png",0),"Empty.");
			Assert.IsNull(MaintAttachments.GetPictureFileError("gradient.png",MaintAttachments.PICTURE_BYTES_MAX));
			Assert.IsNotNull(MaintAttachments.GetPictureFileError("gradient.png",MaintAttachments.PICTURE_BYTES_MAX+1),"Over 20 MB.");
			Assert.IsNull(MaintAttachments.GetPictureContentError(PngBytes()));
			Assert.IsNotNull(MaintAttachments.GetPictureContentError(new byte[] { 1,2,3,4,5,6,7,8 }),"Not a picture.");
			byte[] arrayTruncated=PngBytes().Take(30).ToArray();
			Assert.IsNotNull(MaintAttachments.GetPictureContentError(arrayTruncated),"A cut-off picture.");
			Assert.IsNotNull(MaintAttachments.GetPictureContentError(new byte[0]));
			Assert.IsNotNull(MaintAttachments.GetPictureContentError(null));
		}

		[TestMethod]
		public void Picture_StoredName_KeepsOnlySafeCharacters_AndStaysInTheFolder() {
			DateTime dateTime=new DateTime(2026,12,4,10,15,0);
			Assert.AreEqual("20261204-101500_Gradient _ä__1.png",MaintAttachments.MakeStepPictureFileName(@"C:\pictures\Gradient (ä)#1.png",dateTime));
			string name=MaintAttachments.MakeStepPictureFileName(@"\\server\share\..\..\x.png",dateTime);
			Assert.AreEqual("20261204-101500_x.png",name);
			Assert.IsTrue(MaintAttachments.IsPictureFileNameSafe(name));
			foreach(string fileName in new[] { "",null,"..",@"..\x.png","a/b.png",@"a\b.png","x.exe","C:x.png","x.png\0" }) {
				Assert.IsFalse(MaintAttachments.IsPictureFileNameSafe(fileName),fileName??"(null)");
				Assert.IsNull(MaintAttachments.GetStepPicturePath(5,fileName),"No path for "+(fileName??"(null)"));
			}
			Assert.IsFalse(MaintAttachments.IsPictureFileNameSafe(new string('a',252)+".png"),"Longer than 255.");
		}

		[TestMethod]
		public void Picture_ChangesInTheAuditTrail() {
			List<MaintStep> listOld=new List<MaintStep> {
				new MaintStep { MaintStepNum=1,Description="Compare the strip",ImageFileName="" },
				new MaintStep { MaintStepNum=2,Description="Check the colour",ImageFileName="20261204-101500_old.png" },
				new MaintStep { MaintStepNum=3,Description="Log it",ImageFileName="20261204-101500_log.png" },
			};
			List<MaintStep> listNew=new List<MaintStep> {
				new MaintStep { MaintStepNum=1,Description="Compare the strip",ImageFileName="20261204-111500_strip.png" },
				new MaintStep { MaintStepNum=2,Description="Check the colour",ImageFileName="20261204-111500_new.png" },
				new MaintStep { MaintStepNum=3,Description="Log it",ImageFileName="" },
				new MaintStep { MaintStepNum=0,Description="New step",ImageFileName="20261204-111500_n.png" },
			};
			CollectionAssert.AreEqual(new[] { "picture added to step 1","picture replaced on step 2","picture removed from step 3","picture added to step 4" },
				MaintAudit.GetStepPictureChanges(listOld,listNew));
			Assert.AreEqual(0,MaintAudit.GetStepPictureChanges(listOld,listOld).Count);
		}
		#endregion Step pictures
	}
}
