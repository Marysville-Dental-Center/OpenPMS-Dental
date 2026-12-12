// SREL-1 (docs/specs/scheduling-releases.md, section 3): the Scheduling tab of a planned appointment's window. How the planned visit gets scheduled:
// not released, the patient books it online from the options, or staff schedule it with the preferences. It reads the release from the OpenPMS API
// when the window opens and sends the change when the window saves (SchedulingReleaseSave); the logic is in SchedulingReleaseLogic.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsDental {
	public partial class UserControlSchedulingRelease:UserControl {
		public const string MessageSaveFailed="The planned appointment is saved. Its scheduling release is not: ";
		public const string MessageTryAgain=" Open the planned appointment again to try again.";
		public const string MessageReading="Reading the scheduling release...";
		private const int COL_FROM=0;
		private const int COL_TO=1;
		private const int COL_DAYS=2;
		private const int COL_START=3;
		private const int COL_END=4;
		private static readonly string[] _arrayDayAbbrs={ "Mo","Tu","We","Th","Fr","Sa","Su" };
		private Appointment? _appointment;
		private SchedulingRelease? _schedulingRelease;
		private string _eTag="";
		///<summary>False until the release is read; also when the API does not offer releases or could not be read: then the tab is read only.</summary>
		private bool _isEditable;
		private bool _isFilling;
		///<summary>SREL-3: the choices of how the visit gets scheduled; PatientBooksAnyTime is in the list only when the API serves a release's AnyTime.
		///</summary>
		private enum ChoiceItem {
			NotReleased,
			PatientBooks,
			PatientBooksAnyTime,
			StaffSchedule,
		}
		private readonly Timer _timerPreview=new Timer { Interval=600 };
		private int _previewGeneration;
		///<summary>Raised when the urgency moves the window's ASAP box (true: ASAP).</summary>
		public event Action<bool>? AsapChanged;
		///<summary>For the tests and the gallery: the client to use instead of the program's API connection.</summary>
		public SchedulingReleaseApiClient? ClientOverride;
		///<summary>The window's ASAP box (the appointment's priority, the one record of ASAP; owner 2026-12-07): a staff release's urgency follows it when
		///the release is read and when staff choose staff scheduling. Null: the urgency sets the box, as before (the gallery).</summary>
		public Func<bool>? FuncIsAsapBox;

		public UserControlSchedulingRelease() {
			InitializeComponent();
			FillChoices(isAnyTimeShown:false);
			for(int i=0;i<SchedulingReleaseLogic.ListUrgencies.Count;i++) {
				comboUrgency.Items.Add(Lan.g(this,SchedulingReleaseLogic.GetUrgencyText(SchedulingReleaseLogic.ListUrgencies[i])),
					SchedulingReleaseLogic.ListUrgencies[i]);
			}
			comboUrgency.SelectedIndex=0;
			_timerPreview.Tick+=timerPreview_Tick;
			FillOptionColumns();
			SetEditable(false);
		}

		protected override void Dispose(bool disposing) {
			if(disposing) {
				_timerPreview.Dispose();
				components?.Dispose();
			}
			base.Dispose(disposing);
		}

		///<summary>True on a computer with an OpenPMS API address: the window shows the tab (ui-organization.md, U8).</summary>
		public static bool IsShown() {
			return ApiConnection.GetAddress()!=null;
		}

		private SchedulingReleaseApiClient GetClient() {
			return ClientOverride??new SchedulingReleaseApiClient(ApiConnection.GetSession);
		}

		///<summary>The planned appointment, its patient's other appointments (for After visit) and the operatories to offer.</summary>
		public void Init(Appointment appointment,List<Appointment> listAppointmentsPatient,List<Operatory> listOperatories) {
			_appointment=appointment;
			comboAfter.Items.Clear();
			comboAfter.Items.Add(Lan.g(this,"None"),(Appointment?)null);
			foreach(Appointment appointmentOther in listAppointmentsPatient.Where(x => x.AptNum!=appointment.AptNum
				&& (x.AptStatus==ApptStatus.Planned || x.AptStatus==ApptStatus.Scheduled)).OrderBy(x => x.AptDateTime))
			{
				comboAfter.Items.Add(GetAppointmentText(appointmentOther),appointmentOther);
			}
			comboAfter.SelectedIndex=0;
			comboOps.Items.Clear();
			foreach(Operatory operatory in listOperatories) {
				comboOps.Items.Add(operatory.Abbrev,operatory);
			}
		}

		private string GetAppointmentText(Appointment appointment) {
			string text=appointment.AptStatus==ApptStatus.Planned ? Lan.g(this,"Planned") : appointment.AptDateTime.ToString("d",CultureInfo.CurrentCulture);
			return appointment.ProcDescript=="" ? text : text+": "+appointment.ProcDescript;
		}

		#region Reading
		///<summary>Reads the planned appointment's release in the background and fills the tab; the window stays usable meanwhile.</summary>
		public async void LoadFromApiAsync() {
			try {
				if(_appointment==null) {
					return;
				}
				labelState.Text=Lan.g(this,MessageReading);
				long aptNum=_appointment.AptNum;
				long patNum=_appointment.PatNum;
				SchedulingReleaseApiClient client=GetClient();
				(SchedulingRelease? release,string eTag,bool isServed,bool isAnyTimeServed,string error) result=
					await System.Threading.Tasks.Task.Run(() => Read(client,patNum,aptNum));
				if(IsDisposed) {
					return;
				}
				Fill(result.release,result.eTag,result.isServed,result.error,result.isAnyTimeServed);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("SREL-1: the scheduling release could not be shown: "+ex.GetType().Name);
				if(!IsDisposed) {
					Fill(null,"",isServed:false,Lan.g(this,"The scheduling release could not be read."));
				}
			}
		}

		private static (SchedulingRelease?,string,bool,bool,string) Read(SchedulingReleaseApiClient client,long patNum,long aptNum) {
			try {
				if(!client.IsServed()) {
					return (null,"",false,false,SchedulingReleaseApiClient.MessageNotServed);
				}
				bool isAnyTimeServed=client.IsAnyTimeServed();
				SchedulingReleaseLogic.GetShownByPlannedApt(client.ListForPatient(patNum)).TryGetValue(aptNum,out SchedulingRelease? schedulingRelease);
				if(schedulingRelease==null) {
					return (null,"",true,isAnyTimeServed,"");
				}
				ApiResponse<SchedulingRelease> response=client.Get(schedulingRelease.ReleaseNum);
				return (response.Value,response.ETag,true,isAnyTimeServed,"");
			}
			catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException || ex is SchedulingReleaseNotServedException) {
				ApiLog.Write("SREL-1: the release of planned appointment "+aptNum.ToString(CultureInfo.InvariantCulture)+" could not be read: "
					+ex.GetType().Name);
				return (null,"",false,false,ex.Message);
			}
		}

		///<summary>Fills the tab from the release the API answered (null: not released). error: shown in the state line, and the tab is read only.
		///isAnyTimeServed (SREL-3): the API serves a release's AnyTime, so "Patient books online, any time" is offered; a release read with AnyTime shows
		///it too.</summary>
		public void Fill(SchedulingRelease? schedulingRelease,string eTag,bool isServed,string error,bool isAnyTimeServed=false) {
			_schedulingRelease=schedulingRelease;
			_eTag=eTag;
			_isFilling=true;
			try {
				FillChoices(isAnyTimeServed || schedulingRelease?.AnyTime==true);
				SchedulingReleaseDraft draft=schedulingRelease==null ? new SchedulingReleaseDraft { Notify=true }
					: SchedulingReleaseLogic.IsOpen(schedulingRelease) ? SchedulingReleaseLogic.ToDraft(schedulingRelease)
					: new SchedulingReleaseDraft { Notify=true };//a booked or expired release: a new one may be made
				FillDraft(draft);
				if(GetChoice()==SchedulingReleaseChoice.StaffSchedule && FuncIsAsapBox!=null) {
					SetAsapFromBox(FuncIsAsapBox());//an ASAP set or cleared elsewhere (the ASAP List) is sent with the next save
				}
				if(error!="") {
					labelState.Text=Lan.g(this,error);
				}
				else {
					string state=SchedulingReleaseLogic.GetStateText(schedulingRelease,GetAptDate);
					labelState.Text=state=="" ? Lan.g(this,"Not released") : state;
					if(schedulingRelease?.State==SchedulingReleaseLogic.StateExhausted) {
						labelState.Text+=Lan.g(this,": add options, or hand it to staff");
					}
				}
			}
			finally {
				_isFilling=false;
			}
			SetEditable(isServed && error=="");
			RequestPreview();
		}

		private static DateTime? GetAptDate(long aptNum) {
			Appointment? appointment=Appointments.GetOneApt(aptNum);
			return appointment==null ? (DateTime?)null : appointment.AptDateTime;
		}

		///<summary>The choices of how the visit gets scheduled; "Patient books online, any time" only when isAnyTimeShown. The choice made is kept.</summary>
		private void FillChoices(bool isAnyTimeShown) {
			ChoiceItem choiceItem=comboChoice.Items.Count==0 ? ChoiceItem.NotReleased : comboChoice.GetSelected<ChoiceItem>();
			comboChoice.Items.Clear();
			comboChoice.Items.Add(Lan.g(this,"Not released"),ChoiceItem.NotReleased);
			comboChoice.Items.Add(Lan.g(this,"Patient books online"),ChoiceItem.PatientBooks);
			if(isAnyTimeShown) {
				comboChoice.Items.Add(Lan.g(this,"Patient books online, any time"),ChoiceItem.PatientBooksAnyTime);
			}
			comboChoice.Items.Add(Lan.g(this,"Staff schedule it"),ChoiceItem.StaffSchedule);
			if(choiceItem==ChoiceItem.PatientBooksAnyTime && !isAnyTimeShown) {
				choiceItem=ChoiceItem.PatientBooks;
			}
			comboChoice.SetSelectedEnum(choiceItem);
		}

		///<summary>How the visit gets scheduled, as chosen (any time is PatientBooks, IsAnyTimeChosen).</summary>
		private SchedulingReleaseChoice GetChoice() {
			switch(comboChoice.GetSelected<ChoiceItem>()) {
				case ChoiceItem.PatientBooks:
				case ChoiceItem.PatientBooksAnyTime:
					return SchedulingReleaseChoice.PatientBooks;
				case ChoiceItem.StaffSchedule:
					return SchedulingReleaseChoice.StaffSchedule;
				default:
					return SchedulingReleaseChoice.NotReleased;
			}
		}

		///<summary>SREL-3: "Patient books online, any time" is chosen.</summary>
		private bool IsAnyTimeChosen() {
			return comboChoice.GetSelected<ChoiceItem>()==ChoiceItem.PatientBooksAnyTime;
		}

		private void SetChoice(SchedulingReleaseChoice choice,bool isAnyTime) {
			switch(choice) {
				case SchedulingReleaseChoice.PatientBooks:
					bool isAnyTimeOffered=Enumerable.Range(0,comboChoice.Items.Count).Any(x => comboChoice.Items.GetObjectAt(x) is ChoiceItem item
						&& item==ChoiceItem.PatientBooksAnyTime);
					comboChoice.SetSelectedEnum(isAnyTime && isAnyTimeOffered ? ChoiceItem.PatientBooksAnyTime : ChoiceItem.PatientBooks);
					break;
				case SchedulingReleaseChoice.StaffSchedule:
					comboChoice.SetSelectedEnum(ChoiceItem.StaffSchedule);
					break;
				default:
					comboChoice.SetSelectedEnum(ChoiceItem.NotReleased);
					break;
			}
		}

		private void FillDraft(SchedulingReleaseDraft draft) {
			SetChoice(draft.Choice,draft.IsAnyTime);
			FillOptions(draft.ListWindows);
			textEarliest.Text=draft.DateEarliest==null ? "" : draft.DateEarliest.Value.ToShortDateString();
			textLatest.Text=draft.DateLatest==null ? "" : draft.DateLatest.Value.ToShortDateString();
			textStaffLatest.Text=textLatest.Text;
			for(int i=0;i<comboOps.Items.Count;i++) {
				comboOps.SetSelected(i,comboOps.Items.GetObjectAt(i) is Operatory operatory && draft.ListOperatoryNums.Contains(operatory.OperatoryNum));
			}
			comboAfter.SelectedIndex=0;
			for(int i=1;i<comboAfter.Items.Count;i++) {
				if(comboAfter.Items.GetObjectAt(i) is Appointment appointment && appointment.AptNum==draft.AfterAptNum) {
					comboAfter.SelectedIndex=i;
				}
			}
			textAfterMin.Value=draft.AfterMinDays;
			textAfterMax.Text=draft.AfterMaxDays==null ? "" : draft.AfterMaxDays.Value.ToString(CultureInfo.CurrentCulture);
			textNotePatient.Text=draft.NotePatient;
			textNoteStaff.Text=draft.NoteStaff;
			checkNotify.Checked=draft.Notify;
			comboUrgency.SetSelectedKey<string>(SchedulingReleaseLogic.ListUrgencies.ToList().IndexOf(draft.Urgency),
				x => SchedulingReleaseLogic.ListUrgencies.ToList().IndexOf(x));
			checkMorning.Checked=draft.ListPartsOfDay.Contains("Morning");
			checkAfternoon.Checked=draft.ListPartsOfDay.Contains("Afternoon");
			checkEvening.Checked=draft.ListPartsOfDay.Contains("Evening");
			checkAssistant.Checked=draft.NeedsAssistant;
			checkRecall.Checked=draft.WithNextRecall;
			ShowPanel();
		}

		private void SetEditable(bool isEditable) {
			_isEditable=isEditable;
			foreach(Control control in new Control[] { comboChoice,panelSelf,panelStaff,textNoteStaff,checkNotify }) {
				control.Enabled=isEditable;
			}
			bool isOpen=_schedulingRelease!=null && SchedulingReleaseLogic.IsOpen(_schedulingRelease);
			butWithdraw.Enabled=isEditable && isOpen;
			butHandToStaff.Enabled=isEditable && isOpen && _schedulingRelease!.Mode==SchedulingReleaseLogic.ModeSelf;
		}

		private void ShowPanel() {
			SchedulingReleaseChoice choice=GetChoice();
			panelSelf.Visible=choice!=SchedulingReleaseChoice.StaffSchedule;
			panelStaff.Visible=choice==SchedulingReleaseChoice.StaffSchedule;
			bool isReleased=choice!=SchedulingReleaseChoice.NotReleased;
			panelSelf.Enabled=_isEditable && isReleased;
			textNoteStaff.Enabled=_isEditable && isReleased;
			checkNotify.Enabled=_isEditable && isReleased;
			//SREL-3: any time sets the options and operatories aside; they are cleared, so nothing hidden is sent.
			bool isAnyTime=IsAnyTimeChosen();
			if(isAnyTime) {
				gridOptions.BeginUpdate();
				gridOptions.ListGridRows.Clear();
				gridOptions.EndUpdate();
				for(int i=0;i<comboOps.Items.Count;i++) {
					comboOps.SetSelected(i,false);
				}
			}
			foreach(Control control in new Control[] { butAddOption,butRemoveOption,gridOptions,comboOps }) {
				control.Enabled=!isAnyTime;
			}
		}
		#endregion Reading

		#region Options grid
		private void FillOptionColumns() {
			gridOptions.BeginUpdate();
			gridOptions.Columns.Clear();
			gridOptions.Columns.Add(new GridColumn(Lan.g("TableSchedulingOptions","From"),68) { IsEditable=true });
			gridOptions.Columns.Add(new GridColumn(Lan.g("TableSchedulingOptions","To"),68) { IsEditable=true });
			gridOptions.Columns.Add(new GridColumn(Lan.g("TableSchedulingOptions","Days"),68) { IsEditable=true });
			gridOptions.Columns.Add(new GridColumn(Lan.g("TableSchedulingOptions","Start"),40) { IsEditable=true });
			gridOptions.Columns.Add(new GridColumn(Lan.g("TableSchedulingOptions","End"),40) { IsEditable=true });
			gridOptions.ListGridRows.Clear();
			gridOptions.EndUpdate();
		}

		private void FillOptions(List<SchedulingReleaseWindow> listWindows) {
			gridOptions.BeginUpdate();
			gridOptions.ListGridRows.Clear();
			foreach(SchedulingReleaseWindow window in listWindows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(SchedulingReleaseLogic.ToDateTime(window.DateFrom).ToShortDateString());
				gridRow.Cells.Add(SchedulingReleaseLogic.ToDateTime(window.DateTo).ToShortDateString());
				gridRow.Cells.Add(FormatDays(window.Days));
				gridRow.Cells.Add(window.Start);
				gridRow.Cells.Add(window.End);
				gridOptions.ListGridRows.Add(gridRow);
			}
			gridOptions.EndUpdate();
		}

		///<summary>"Tu Th"; "" for every day.</summary>
		public static string FormatDays(List<string>? listDays) {
			if(listDays==null || listDays.Count==0 || listDays.Count==7) {
				return "";
			}
			return string.Join(" ",SchedulingReleaseLogic.ListWeekdays.Select((x,i) => listDays.Contains(x) ? _arrayDayAbbrs[i] : "").Where(x => x!=""));
		}

		///<summary>The weekdays of "Tu Th" (two letters, any case; spaces or commas); null when a word is not a day.</summary>
		public static List<string>? ParseDays(string text) {
			List<string> listDays=new List<string>();
			foreach(string word in text.Split(new[] { ' ',',' },StringSplitOptions.RemoveEmptyEntries)) {
				int index=Array.FindIndex(_arrayDayAbbrs,x => word.Length>=2 && string.Equals(x,word.Substring(0,2),StringComparison.OrdinalIgnoreCase));
				if(index<0) {
					return null;
				}
				if(!listDays.Contains(SchedulingReleaseLogic.ListWeekdays[index])) {
					listDays.Add(SchedulingReleaseLogic.ListWeekdays[index]);
				}
			}
			return SchedulingReleaseLogic.ListWeekdays.Where(listDays.Contains).ToList();
		}

		private void butAddOption_Click(object sender,EventArgs e) {
			DateTime dateFrom=DateTime.Today.AddDays(1);
			GridRow gridRow=new GridRow();
			gridRow.Cells.Add(dateFrom.ToShortDateString());
			gridRow.Cells.Add(dateFrom.AddDays(20).ToShortDateString());
			gridRow.Cells.Add("");
			gridRow.Cells.Add("08:00");
			gridRow.Cells.Add("17:00");
			gridOptions.BeginUpdate();
			gridOptions.ListGridRows.Add(gridRow);
			gridOptions.EndUpdate();
			RequestPreview();
		}

		private void butRemoveOption_Click(object sender,EventArgs e) {
			int index=gridOptions.GetSelectedIndex();
			if(index<0) {
				MsgBox.Show(this,"Select an option first.");
				return;
			}
			gridOptions.BeginUpdate();
			gridOptions.ListGridRows.RemoveAt(index);
			gridOptions.EndUpdate();
			RequestPreview();
		}

		private void gridOptions_CellLeave(object sender,ODGridClickEventArgs e) {
			RequestPreview();
		}

		///<summary>The options as typed; error names the first that cannot be read.</summary>
		private List<SchedulingReleaseWindow> GetOptions(out string error) {
			error="";
			List<SchedulingReleaseWindow> listWindows=new List<SchedulingReleaseWindow>();
			for(int i=0;i<gridOptions.ListGridRows.Count;i++) {
				GridRow gridRow=gridOptions.ListGridRows[i];
				List<string>? listDays=ParseDays(gridRow.Cells[COL_DAYS].Text);
				if(!DateTime.TryParse(gridRow.Cells[COL_FROM].Text,CultureInfo.CurrentCulture,DateTimeStyles.None,out DateTime dateFrom)
					|| !DateTime.TryParse(gridRow.Cells[COL_TO].Text,CultureInfo.CurrentCulture,DateTimeStyles.None,out DateTime dateTo))
				{
					error=Lan.g(this,"Option")+" "+(i+1).ToString(CultureInfo.CurrentCulture)+": "+Lan.g(this,"a date cannot be read.");
					return listWindows;
				}
				if(listDays==null) {
					error=Lan.g(this,"Option")+" "+(i+1).ToString(CultureInfo.CurrentCulture)+": "+Lan.g(this,"days are written Mo Tu We Th Fr Sa Su.");
					return listWindows;
				}
				listWindows.Add(new SchedulingReleaseWindow { DateFrom=SchedulingReleaseLogic.ToDateOnly(dateFrom),DateTo=SchedulingReleaseLogic.ToDateOnly(dateTo),
					Days=listDays.Count==0 ? null : listDays,Start=gridRow.Cells[COL_START].Text.Trim(),End=gridRow.Cells[COL_END].Text.Trim() });
			}
			return listWindows;
		}
		#endregion Options grid

		#region Editing
		private void comboChoice_SelectionChangeCommitted(object sender,EventArgs e) {
			ShowPanel();
			if(GetChoice()==SchedulingReleaseChoice.StaffSchedule) {
				FollowAsapBoxOrSetIt();
			}
			RequestPreview();
		}

		private void comboUrgency_SelectionChangeCommitted(object sender,EventArgs e) {
			AsapChanged?.Invoke(SchedulingReleaseLogic.IsAsap(comboUrgency.GetSelected<string>()));
		}

		///<summary>The window's ASAP box was ticked or cleared: for a staff release the urgency follows (one concept, owner 2026-12-07).</summary>
		public void SetAsapFromBox(bool isAsap) {
			if(GetChoice()!=SchedulingReleaseChoice.StaffSchedule) {
				return;
			}
			string urgency=SchedulingReleaseLogic.UrgencyAfterAsapBox(isAsap,comboUrgency.GetSelected<string>());
			comboUrgency.SelectedIndex=SchedulingReleaseLogic.ListUrgencies.ToList().IndexOf(urgency);
		}

		///<summary>Staff scheduling was chosen: the urgency starts from the window's ASAP box (an ASAP appointment stays ASAP), or, without the box,
		///sets it.</summary>
		private void FollowAsapBoxOrSetIt() {
			if(FuncIsAsapBox!=null) {
				SetAsapFromBox(FuncIsAsapBox());
				return;
			}
			AsapChanged?.Invoke(SchedulingReleaseLogic.IsAsap(comboUrgency.GetSelected<string>()));
		}

		private void butWithdraw_Click(object sender,EventArgs e) {
			SetChoice(SchedulingReleaseChoice.NotReleased,isAnyTime:false);
			ShowPanel();
			labelState.Text=Lan.g(this,"Withdrawn when the appointment is saved");
		}

		private void butHandToStaff_Click(object sender,EventArgs e) {
			SetChoice(SchedulingReleaseChoice.StaffSchedule,isAnyTime:false);
			ShowPanel();
			FollowAsapBoxOrSetIt();
			labelState.Text=Lan.g(this,"Handed to staff when the appointment is saved");
		}

		private void Option_Changed(object? sender,EventArgs e) {
			RequestPreview();
		}

		///<summary>The group's values. error: what cannot be read or is wrong ("" when they can be sent).</summary>
		public SchedulingReleaseDraft GetDraft(out string error) {
			SchedulingReleaseChoice choice=GetChoice();
			bool isStaff=choice==SchedulingReleaseChoice.StaffSchedule;
			bool isAnyTime=!isStaff && IsAnyTimeChosen();
			error="";
			List<SchedulingReleaseWindow> listWindows=isStaff || isAnyTime ? new List<SchedulingReleaseWindow>() : GetOptions(out error);
			SchedulingReleaseDraft draft=new SchedulingReleaseDraft {
				Choice=choice,
				IsAnyTime=isAnyTime,
				ProvNum=_schedulingRelease?.ProvNum??0,
				ListWindows=listWindows,
				ListOperatoryNums=isStaff ? (_schedulingRelease?.OperatoryNums?.ToList()??new List<long>())
					: isAnyTime ? new List<long>() : comboOps.GetListSelected<Operatory>().Select(x => x.OperatoryNum).ToList(),
				DateEarliest=isStaff || !textEarliest.IsValid() || textEarliest.Text=="" ? (DateTime?)null : textEarliest.Value,
				DateLatest=ReadLatest(isStaff ? textStaffLatest : textLatest),
				NotePatient=isStaff ? (_schedulingRelease?.NotePatient??"") : textNotePatient.Text,
				NoteStaff=textNoteStaff.Text,
				Notify=checkNotify.Checked,
				Urgency=comboUrgency.GetSelected<string>()??SchedulingReleaseLogic.UrgencyRoutine,
				NeedsAssistant=checkAssistant.Checked,
				WithNextRecall=checkRecall.Checked,
			};
			if(checkMorning.Checked) {
				draft.ListPartsOfDay.Add("Morning");
			}
			if(checkAfternoon.Checked) {
				draft.ListPartsOfDay.Add("Afternoon");
			}
			if(checkEvening.Checked) {
				draft.ListPartsOfDay.Add("Evening");
			}
			if(!isStaff && comboAfter.GetSelected<Appointment?>() is Appointment appointmentAfter) {
				draft.AfterAptNum=appointmentAfter.AptNum;
				draft.AfterMinDays=textAfterMin.IsValid() ? textAfterMin.Value : 0;
				draft.AfterMaxDays=textAfterMax.Text.Trim()=="" || !textAfterMax.IsValid() ? (int?)null : textAfterMax.Value;
			}
			else if(isStaff && _schedulingRelease?.After!=null) {
				draft.AfterAptNum=_schedulingRelease.After.AptNum;
				draft.AfterMinDays=_schedulingRelease.After.MinDays;
				draft.AfterMaxDays=_schedulingRelease.After.MaxDays;
			}
			if(error=="" && choice!=SchedulingReleaseChoice.NotReleased) {
				if(!textEarliest.IsValid() || !textLatest.IsValid() || !textStaffLatest.IsValid() || !textAfterMin.IsValid() || !textAfterMax.IsValid()) {
					error=Lan.g(this,"Fix the fields marked in red first.");
				}
				else {
					error=string.Join(" ",SchedulingReleaseLogic.Validate(draft,DateTime.Today).Select(x => Lan.g(this,x)));
				}
			}
			return draft;
		}

		private static DateTime? ReadLatest(ValidDate validDate) {
			return !validDate.IsValid() || validDate.Text=="" ? (DateTime?)null : validDate.Value;
		}
		#endregion Editing

		#region Preview
		private void RequestPreview() {
			if(_isFilling) {
				return;
			}
			_timerPreview.Stop();
			if(!_isEditable || GetChoice()!=SchedulingReleaseChoice.PatientBooks) {
				labelPreview.Text="";
				return;
			}
			_timerPreview.Start();
		}

		///<summary>Asks the API how many open times the options give (previewSchedulingReleaseSlots), off the UI thread; only the latest answer is
		///shown.</summary>
		private async void timerPreview_Tick(object? sender,EventArgs e) {
			_timerPreview.Stop();
			try {
				if(_appointment==null) {
					return;
				}
				SchedulingReleaseDraft draft=GetDraft(out string error);
				if(error!="") {
					labelPreview.Text=error;
					return;
				}
				int generation=++_previewGeneration;
				SchedulingReleaseCreate create=SchedulingReleaseLogic.ToCreate(draft,_appointment.AptNum);
				SchedulingReleaseApiClient client=GetClient();
				DateTime dateFrom=DateTime.Today.AddDays(1);
				string text=await System.Threading.Tasks.Task.Run(() => {
					try {
						return SchedulingReleaseLogic.GetPreviewText(client.Preview(create,dateFrom,SchedulingReleaseLogic.PreviewDays));
					}
					catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException || ex is SchedulingReleaseNotServedException) {
						ApiLog.Write("SREL-1: the preview could not be read: "+ex.GetType().Name);
						return "The open times could not be counted.";
					}
				});
				if(IsDisposed || generation!=_previewGeneration) {
					return;
				}
				labelPreview.Text=Lan.g(this,text);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("SREL-1: the preview failed: "+ex.GetType().Name);
			}
		}
		#endregion Preview

		#region Saving
		///<summary>Before the appointment is saved: false, with the reason shown, when the group's values cannot be sent.</summary>
		public bool IsValidToSave() {
			if(!_isEditable) {
				return true;//read only: nothing is sent
			}
			GetDraft(out string error);
			if(error=="") {
				return true;
			}
			MessageBox.Show(this,error,Lan.g(this,"Scheduling"));
			return false;
		}

		///<summary>After the appointment is saved: sends the group's change (SchedulingReleaseSave). A refusal is shown with the API's words; the
		///appointment stays saved either way.</summary>
		public void SaveAfterAppointment() {
			if(!_isEditable || _appointment==null) {
				return;
			}
			SchedulingReleaseDraft draft=GetDraft(out string error);
			if(error!="") {
				return;
			}
			string keyBase="opms-srel"+_appointment.AptNum.ToString(CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N").Substring(0,12);
			string failure="";
			SchedulingReleaseApiClient client=GetClient();
			SchedulingRelease? schedulingRelease=_schedulingRelease;
			string eTag=_eTag;
			long aptNum=_appointment.AptNum;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Saving the scheduling release...");
			progressWin.ActionMain=() => {
				try {
					SchedulingReleaseSave save=SchedulingReleaseSave.Run(client,draft,schedulingRelease,eTag,aptNum,keyBase);
					ApiLog.Write("SREL-1: planned appointment "+aptNum.ToString(CultureInfo.InvariantCulture)+": "+save.Kind+".");
				}
				catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException || ex is SchedulingReleaseNotServedException) {
					ApiLog.Write("SREL-1: the release of planned appointment "+aptNum.ToString(CultureInfo.InvariantCulture)+" was not saved: "
						+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					failure=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(failure!="") {
				MessageBox.Show(this,Lan.g(this,MessageSaveFailed)+failure+Lan.g(this,MessageTryAgain),Lan.g(this,"Scheduling"));
			}
		}
		#endregion Saving
	}
}
