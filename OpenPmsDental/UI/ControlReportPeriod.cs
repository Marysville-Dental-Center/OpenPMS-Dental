// RPT-PERIOD (docs/specs/report-periods.md): the period row of every report with a date range: [<] [Period] [>]. The Period box fills the
// report's own From and To; the arrows step them back or forward by their own length (a day, a week, a month, a quarter, a year, or as many
// days); dates the user types or picks make the box say which period they are, or Custom. The report keeps its own From and To editors and
// hands them over with Bind. Made in code on the UI-12 grid.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.UI {
	public class ControlReportPeriod:UserControl {
		public const int WIDTH_ARROW=34;
		public const int WIDTH_COMBO=124;
		private Button butPrevious=null!;
		private ComboBox comboPeriod=null!;
		private Button butNext=null!;
		private Func<(DateTime DateFrom,DateTime DateTo)?>? _funcGetRange;
		private Action<DateTime,DateTime>? _actionSetRange;
		private bool _isFilling;
		///<summary>The range a report opened outside the Reports window was handed (ReportPeriodRows.HandOver), applied when it is shown.</summary>
		private (DateTime DateFrom,DateTime DateTo)? _rangeOnShown;
		private Form? _formShownHooked;

		///<summary>After the Period box or an arrow changed the report's From and To.</summary>
		public event EventHandler? EventRangeChanged;

		///<summary>Today's date comes from here, so a test can fix it.</summary>
		public TimeProvider TimeProvider { get; set; }=TimeProvider.System;

		///<summary>The first day of the week, as Windows' regional settings have it (owner, 2026-12-18).</summary>
		public static DayOfWeek GetFirstDayOfWeek() {
			return CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek;
		}

		public ControlReportPeriod() {
			Font=LayoutManagerForms.FontInitial;
			BuildControls();
		}

		///<summary>The period the box shows.</summary>
		public EnumReportPeriod Period {
			get {
				return comboPeriod.SelectedIndex<0 ? EnumReportPeriod.Custom : (EnumReportPeriod)comboPeriod.SelectedIndex;
			}
		}

		///<summary>Hands over the report's own From and To: funcGetRange reads them (null while one is invalid or empty), actionSetRange writes
		///them. The box then shows the period they are.</summary>
		public void Bind(Func<(DateTime DateFrom,DateTime DateTo)?> funcGetRange,Action<DateTime,DateTime> actionSetRange) {
			_funcGetRange=funcGetRange;
			_actionSetRange=actionSetRange;
			SyncFromDates();
		}

		///<summary>The range to fill From and To with when the window is first shown, after its own Load has set its defaults.</summary>
		public void SetRangeOnShown(DateTime dateFrom,DateTime dateTo) {
			_rangeOnShown=(dateFrom.Date,dateTo.Date);
		}

		///<summary>When the window is first shown (after its Load set its own dates): a range handed over, else the period of an open Reports
		///window (a report opened from it, RPT-PERIOD part 2), else the box names the window's own dates.</summary>
		protected override void OnHandleCreated(EventArgs e) {
			base.OnHandleCreated(e);
			Form? form=FindForm();
			if(form==null || form==_formShownHooked) {
				return;
			}
			_formShownHooked=form;
			form.Shown+=form_Shown;
		}

		private void form_Shown(object? sender,EventArgs e) {
			Form form=(Form)sender!;
			form.Shown-=form_Shown;
			if(_rangeOnShown!=null) {
				SetRange(_rangeOnShown.Value.DateFrom,_rangeOnShown.Value.DateTo);
				return;
			}
			IReportPeriodSource? reportPeriodSource=Application.OpenForms.OfType<IReportPeriodSource>().FirstOrDefault(x => x!=form);
			if(reportPeriodSource!=null && reportPeriodSource.TryGetReportRange(out DateTime dateFrom,out DateTime dateTo)) {
				SetRange(dateFrom,dateTo);
				return;
			}
			SyncFromDates();
		}

		///<summary>Fills From and To with the period's range today.</summary>
		public void SetPeriod(EnumReportPeriod period) {
			if(period==EnumReportPeriod.Custom) {
				ShowPeriod(EnumReportPeriod.Custom);
				return;
			}
			(DateTime dateFrom,DateTime dateTo)=ReportPeriods.GetRange(period,Today(),GetFirstDayOfWeek());
			SetRange(dateFrom,dateTo);
		}

		///<summary>Fills From and To, and shows the period they are.</summary>
		public void SetRange(DateTime dateFrom,DateTime dateTo) {
			_actionSetRange?.Invoke(dateFrom.Date,dateTo.Date);
			SyncFromDates();
			EventRangeChanged?.Invoke(this,EventArgs.Empty);
		}

		///<summary>The report calls this when the user typed or picked a date: the box says which period From and To are, or Custom.</summary>
		public void SyncFromDates() {
			(DateTime DateFrom,DateTime DateTo)? range=_funcGetRange?.Invoke();
			if(range==null) {
				ShowPeriod(EnumReportPeriod.Custom);
				return;
			}
			ShowPeriod(ReportPeriods.GetPeriod(range.Value.DateFrom,range.Value.DateTo,Today(),GetFirstDayOfWeek()));
		}

		private DateTime Today() {
			return TimeProvider.GetLocalNow().Date;
		}

		private void ShowPeriod(EnumReportPeriod period) {
			_isFilling=true;
			comboPeriod.SelectedIndex=(int)period;
			_isFilling=false;
		}

		private void comboPeriod_SelectionChangeCommitted(object? sender,EventArgs e) {
			if(_isFilling) {
				return;
			}
			SetPeriod(Period);
		}

		private void Step(int direction) {
			(DateTime DateFrom,DateTime DateTo)? range=_funcGetRange?.Invoke();
			if(range==null) {
				MsgBox.Show(this,"Please fix the From and To dates first.");
				return;
			}
			(DateTime dateFrom,DateTime dateTo)=ReportPeriods.Step(range.Value.DateFrom,range.Value.DateTo,direction,GetFirstDayOfWeek());
			SetRange(dateFrom,dateTo);
		}

		private void BuildControls() {
			SuspendLayout();
			butPrevious=new Button { Location=new Point(0,0),Size=new Size(WIDTH_ARROW,UiGrid.FIELD_HEIGHT+1),Name="butPrevious",Icon=EnumIcons.ArrowLeft };
			butPrevious.Click+=(sender,e) => Step(-1);
			comboPeriod=new ComboBox { Location=new Point(butPrevious.Right+UiGrid.ITEM_GAP,0),Size=new Size(WIDTH_COMBO,UiGrid.FIELD_HEIGHT+1),Name="comboPeriod" };
			foreach(EnumReportPeriod period in Enum.GetValues(typeof(EnumReportPeriod))) {
				comboPeriod.Items.Add(ReportPeriods.GetText(period));
			}
			comboPeriod.SelectedIndex=(int)EnumReportPeriod.Custom;
			comboPeriod.SelectionChangeCommitted+=comboPeriod_SelectionChangeCommitted;
			butNext=new Button { Location=new Point(comboPeriod.Right+UiGrid.ITEM_GAP,0),Size=new Size(WIDTH_ARROW,UiGrid.FIELD_HEIGHT+1),Name="butNext",Icon=EnumIcons.ArrowRight };
			butNext.Click+=(sender,e) => Step(1);
			Controls.Add(butPrevious);
			Controls.Add(comboPeriod);
			Controls.Add(butNext);
			Size=new Size(butNext.Right,UiGrid.FIELD_HEIGHT+1);
			Name="ControlReportPeriod";
			ResumeLayout(false);
		}
	}
}
