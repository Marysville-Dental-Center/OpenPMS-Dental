// The schedule copy (docs/specs/schedule-copy.md, section 4): the list of the appointments that this computer kept of today and the next open day, for the time in which the OpenPMS API is away. For reading only: nothing
// opens from here and nothing is saved. Every look at a day, and every printing, is written down for the audit trail.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace OpenPmsDental {
	public partial class FormScheduleCopy:FormODBase {
		private readonly ScheduleCopy _scheduleCopy;
		private readonly Action<ScheduleCopyUseKind,DateTime> _actionUse;
		private readonly Func<bool> _funcIsBack;
		private readonly bool _isScheduleBehind;
		private readonly Func<DateTime> _funcGetNow;
		private readonly Timer _timerBack=new Timer { Interval=3000 };
		private bool _isBack;
		private int _pagesPrinted;

		///<param name="actionUse">Writes down that a day was opened or printed.</param>
		///<param name="funcIsBack">Whether the schedule can be seen again. It must not wait.</param>
		///<param name="isScheduleBehind">The Appointments module is behind this window; false in front of the log-on window.</param>
		public FormScheduleCopy(ScheduleCopy scheduleCopy,Action<ScheduleCopyUseKind,DateTime> actionUse,Func<bool> funcIsBack,bool isScheduleBehind,Func<DateTime> funcGetNow) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_scheduleCopy=scheduleCopy;
			_actionUse=actionUse;
			_funcIsBack=funcIsBack;
			_isScheduleBehind=isScheduleBehind;
			_funcGetNow=funcGetNow;
			_timerBack.Tick+=(sender,e) => ShowWhetherBack();
			Disposed+=(sender,e) => _timerBack.Dispose();
		}

		///<summary>With the uses kept on this computer. They are written in the background.</summary>
		public static FormScheduleCopy Make(ScheduleCopy scheduleCopy,Func<bool> funcIsBack,bool isScheduleBehind) {
			return new FormScheduleCopy(scheduleCopy,(scheduleCopyUseKind,date) => {
				DateTime dateTimeNow=AppointmentPeriodReads.GetNow();
				System.Threading.Tasks.Task.Run(() => ScheduleCopies.GetUses().Add(scheduleCopyUseKind,scheduleCopy,date,dateTimeNow));//says in the log when it can't
			},funcIsBack,isScheduleBehind,AppointmentPeriodReads.GetNow);
		}

		private void FormScheduleCopy_Load(object sender,EventArgs e) {
			butPrint.Visible=ScheduleCopies.IsPrintAllowed;
			comboSort.Items.Add(Lan.g(this,"Operatory"));
			comboSort.Items.Add(Lan.g(this,"Time"));
			comboSort.SelectedIndex=0;
			DateTime dateToday=_funcGetNow().Date;
			foreach(ScheduleCopyDay scheduleCopyDay in _scheduleCopy.Days) {
				comboDay.Items.Add(scheduleCopyDay.Date.ToString("D",CultureInfo.CurrentCulture)+(scheduleCopyDay.Date==dateToday ? " ("+Lan.g(this,"today")+")" : ""),scheduleCopyDay);
			}
			comboDay.SelectedIndex=Math.Max(0,_scheduleCopy.Days.FindIndex(x => x.Date>=dateToday));
			ShowDay();
			ShowWhetherBack();
			_timerBack.Start();
		}

		private ScheduleCopyDay GetDay() {
			return comboDay.GetSelected<ScheduleCopyDay>();
		}

		private void comboDay_SelectionChangeCommitted(object sender,EventArgs e) {
			ShowDay();
		}

		private void comboSort_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void ShowDay() {
			_actionUse(ScheduleCopyUseKind.Opened,GetDay().Date);
			labelAlerts.Text=ScheduleCopyTexts.GetFootnote(_scheduleCopy,GetDay());
			FillGrid();
		}

		private void ShowWhetherBack() {
			_isBack|=_funcIsBack();
			Color colorBack=_isBack ? UiTheme.GetColor(EnumUiColor.AccentSubtle) : UiTheme.WarningSubtle;
			panelWarning.BackColor=colorBack;
			labelWarning.BackColor=colorBack;
			labelWarning.ForeColor=UiTheme.Text;
			butSchedule.Visible=_isBack && _isScheduleBehind;
			if(!_isBack) {
				labelWarning.Text=ScheduleCopyTexts.GetWarning(_scheduleCopy.CopiedAt);
				return;
			}
			labelWarning.Text=_isScheduleBehind ? Lan.g(this,"The schedule is back. Enter there what you wrote down.")
				: Lan.g(this,"The OpenPMS API answers again. Close this window and sign in to see the schedule.");
			_timerBack.Stop();
		}

		///<param name="isForPaper">The list that is printed has no note of the staff.</param>
		private void FillGrid(bool isForPaper=false) {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			void addColumn(string text,int width) {
				gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,text),width));
			}
			addColumn("Time",70);
			addColumn("Operatory",80);
			addColumn("Provider",90);
			addColumn("Patient",160);
			addColumn("Phone",130);
			addColumn("Procedures",160);
			addColumn("Status",100);
			addColumn("Medical",190);
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Note"),180) { IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			IEnumerable<ScheduleCopyEntry> enumerableEntries=GetDay().Entries;
			enumerableEntries=comboSort.SelectedIndex==0 ? enumerableEntries.OrderBy(x => x.OperatoryOrder).ThenBy(x => x.Operatory).ThenBy(x => x.Time)
				: enumerableEntries.OrderBy(x => x.Time).ThenBy(x => x.OperatoryOrder).ThenBy(x => x.Operatory);
			foreach(ScheduleCopyEntry scheduleCopyEntry in enumerableEntries) {
				GridRow row=new GridRow();
				row.Cells.Add(scheduleCopyEntry.Time.ToShortTimeString()+"\r\n"+scheduleCopyEntry.Minutes+" "+Lan.g(this,"min"));
				row.Cells.Add(scheduleCopyEntry.Operatory);
				row.Cells.Add(scheduleCopyEntry.Provider);
				row.Cells.Add(scheduleCopyEntry.PatientName+(scheduleCopyEntry.Birthdate==null ? "" : "\r\n"+Lan.g(this,"Born")+" "+scheduleCopyEntry.Birthdate.Value.ToShortDateString())
					+"\r\n"+Lan.g(this,"Patient")+" "+scheduleCopyEntry.PatNum);
				row.Cells.Add(ScheduleCopyTexts.GetPhones(scheduleCopyEntry));
				row.Cells.Add(scheduleCopyEntry.Procedures);
				row.Cells.Add(string.Join("\r\n",new[] { scheduleCopyEntry.Status,scheduleCopyEntry.Confirmation }.Where(x => x!="")));
				row.Cells.Add(ScheduleCopyTexts.GetAlerts(scheduleCopyEntry,isForPaper));
				row.Cells.Add(scheduleCopyEntry.Note);
				if(ScheduleCopyTexts.IsAlert(scheduleCopyEntry)) {
					row.Cells[7].ColorBackG=UiTheme.WarningSubtle;
				}
				row.Tag=scheduleCopyEntry;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		#region Printing
		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			//No entry of its own in the audit trail: that needs the API, which has the line from the use when it is back.
			FillGrid(isForPaper:true);
			try {
				if(PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,null,PrintoutOrientation.Landscape)) {
					_actionUse(ScheduleCopyUseKind.Printed,GetDay().Date);
				}
			}
			finally {
				FillGrid();
			}
		}

		private void pd_PrintPage(object sender,PrintPageEventArgs e) {
			e.HasMorePages=PrintPage(e.Graphics!,e.MarginBounds);
		}

		///<summary>One page; true when there are more.</summary>
		private bool PrintPage(Graphics g,Rectangle bounds) {
			int y=bounds.Top;
			if(_pagesPrinted==0) {
				using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
				using Font fontText=new Font("Arial",9);
				foreach((string text,Font font) in new[] { (Lan.g(this,"Copy of the schedule")+": "+GetDay().Date.ToString("D",CultureInfo.CurrentCulture),fontHeading),
					(ScheduleCopyTexts.GetWarning(_scheduleCopy.CopiedAt),fontText),(ScheduleCopyTexts.GetFootnote(_scheduleCopy,GetDay()),fontText) }.Where(x => x.Item1!=""))
				{
					SizeF sizeF=g.MeasureString(text,font,bounds.Width);
					g.DrawString(text,font,Brushes.Black,new RectangleF(bounds.Left,y,bounds.Width,sizeF.Height+1));
					y+=(int)Math.Ceiling(sizeF.Height)+4;
				}
			}
			return gridMain.PrintPage(g,_pagesPrinted++,bounds,y)==-1;
		}
		#endregion Printing

		private void butSchedule_Click(object sender,EventArgs e) {
			Close();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
