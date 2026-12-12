// The gallery of SREL-1 (docs/specs/scheduling-releases.md, sections 3 and 4): a planned appointment's window with the Comm Log and Scheduling tabs,
// the Chart's Planned Appts tab, Treatment Plan's Plan + Release and the tracker's Released filter, as FitGallery draws them. FitGallery runs no Load
// and has no database, so the state is filled here, only when OPMS_UI_SREL_GALLERY_STATE is set: "before" the Chart's tab and the tracker as they
// were, with fictional rows; for the appointment window "comm" the Comm Log tab, "self" the Scheduling tab with a release the patient books online,
// "staff" one staff schedule, "anytime" (SREL-3) one the patient books at any time in the provider's schedule; for the other three any of those
// draws them with the release parts. Fictional appointments, operatories and notes only. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of a planned appointment's Scheduling tab (FitGallery, after its sample content).</summary>
	public static class SchedulingReleaseGallery {
		public const string VARIABLE_STATE="OPMS_UI_SREL_GALLERY_STATE";
		public const string WINDOW_APPT_EDIT="OpenPmsDental.FormApptEdit";
		public const string WINDOW_CHART="OpenPmsDental.ControlChart";
		public const string WINDOW_TREAT="OpenPmsDental.ControlTreat";
		public const string WINDOW_TRACKER="OpenPmsDental.FormTrackNext";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			bool isAfter=state=="comm" || state=="self" || state=="staff" || state=="anytime";
			if(window==WINDOW_CHART && (isAfter || state=="before")) {
				PrepareChart(root,isAfter);
				return;
			}
			if(window==WINDOW_TREAT && isAfter) {
				Call(root,"SchedulingReleases_AddButton");
				return;
			}
			if(window==WINDOW_TRACKER && (isAfter || state=="before")) {
				Form? formTracker=root as Form ?? root.FindForm();
				if(formTracker!=null) {
					PrepareTracker(formTracker,isAfter);
				}
				return;
			}
			if(window!=WINDOW_APPT_EDIT || !isAfter) {
				return;
			}
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			Appointment appointment=new Appointment { AptNum=40,PatNum=4,AptStatus=ApptStatus.Planned,ProcDescript="Crn #3",ClinicNum=0 };
			Appointment appointmentPrep=new Appointment { AptNum=41,PatNum=4,AptStatus=ApptStatus.Scheduled,ProcDescript="Prep #3",
				AptDateTime=new DateTime(2026,3,10,9,0,0) };
			List<Appointment> listAppointments=new List<Appointment> { appointment,appointmentPrep };
			Set(form,"_appointment",appointment);
			Set(form,"_isPlanned",true);
			//What Load hides for a planned appointment.
			foreach(string name in new[] { "labelStatus","comboStatus","butDelete" }) {
				((Control)Get(form,name)).Visible=false;
			}
			Set(form,"_listAppointments",listAppointments);
			Set(form,"IsOpenAtScheduling",state!="comm");
			Call(form,"Scheduling_MakeTabs");
			UserControlSchedulingRelease userControl=(UserControlSchedulingRelease)Get(form,"_userControlSchedulingRelease");
			userControl.Font=form.Font;
			List<Operatory> listOperatories=new List<Operatory> {
				new Operatory { OperatoryNum=1,Abbrev="OP1" },new Operatory { OperatoryNum=2,Abbrev="OP2" },new Operatory { OperatoryNum=3,Abbrev="HYG1" } };
			userControl.Init(appointment,listAppointments,listOperatories);
			SchedulingRelease schedulingRelease=state=="staff" ? MakeStaffRelease() : MakeSelfRelease();
			if(state=="anytime") {
				schedulingRelease.AnyTime=true;
				schedulingRelease.OperatoryNums=new List<long>();
				schedulingRelease.Windows=new List<SchedulingReleaseWindow>();
			}
			if(state=="staff") {
				//The appointment's priority, the one record of ASAP: an ASAP staff release's planned appointment is ASAP (the API sets it from the urgency),
				//and the release read follows the box (docs/specs/scheduling-releases.md, section 3).
				((OpenPmsDental.UI.CheckBox)Get(form,"checkASAP")).Checked=true;
			}
			userControl.Fill(schedulingRelease,"\"r1\"",isServed:true,"",isAnyTimeServed:true);
			//Made after FitGallery's 150% font pass: the tabs' texts at the scale, as LayoutManager gives them on a 150% screen (as HeldClaimsGallery).
			string textScale=Environment.GetEnvironmentVariable(FitGallery.VARIABLE_SCALE)??"";
			if(textScale.Trim()!="") {
				float scale=float.Parse(textScale.Trim(),CultureInfo.InvariantCulture);
				Control tabControl=(Control)Get(form,"_tabControlComm");
				DesignSheetWindows.CreateHandles(tabControl);//the shown page lays itself out again with zoom-only fonts (as FitGallery settles)
				Font fontBody=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
				tabControl.Font=fontBody;
				foreach(string name in new[] { "comboChoice","comboOps","comboAfter","comboUrgency" }) {
					((Control)Get(userControl,name)).Font=fontBody;
				}
				GridStyleGallery.ScaleFontsAsWindowsDoes(userControl,scale);//the tab control hosts its pages itself: the walk starts at the page's control
			}
			if(state=="self") {
				((Control)Get(userControl,"labelPreview")).Text="12 open times in the next 3 weeks.";
			}
			if(state=="anytime") {
				((Control)Get(userControl,"labelPreview")).Text="46 open times in the next 3 weeks.";
			}
		}

		///<summary>The Chart's Planned Appts tab shown, with three fictional planned appointments; after, the Scheduling column with their lines.</summary>
		private static void PrepareChart(Control root,bool isAfter) {
			OpenPmsDental.UI.TabControl tabControlProc=(OpenPmsDental.UI.TabControl)Get(root,"tabControlProc");
			tabControlProc.SelectedTab=(OpenPmsDental.UI.TabPage)Get(root,"tabPlanned");
			OpenPmsDental.UI.GridOD gridPlanned=(OpenPmsDental.UI.GridOD)Get(root,"gridPlanned");
			gridPlanned.BeginUpdate();
			Call(root,"FillPlannedColumns",isAfter);
			gridPlanned.ListGridRows.Clear();
			string[][] arrayRows={
				new[] { "1","60","Prep #3","Seat in 2 weeks","03/10/2026","" },
				new[] { "2","90","Crn #3","Lab case","","Online until Apr 30" },
				new[] { "3","40","2 Fillings","","","Staff - ASAP" },
			};
			for(int i=0;i<arrayRows.Length;i++) {
				OpenPmsDental.UI.GridRow gridRow=new OpenPmsDental.UI.GridRow();
				for(int c=0;c<(isAfter ? 6 : 5);c++) {
					gridRow.Cells.Add(arrayRows[i][c]);
				}
				gridRow.Tag=(long)(41+i);
				gridPlanned.ListGridRows.Add(gridRow);
			}
			gridPlanned.EndUpdate();
		}

		///<summary>The tracker with fictional planned appointments; after, Released ticked and the Release column.</summary>
		private static void PrepareTracker(Control root,bool isAfter) {
			if(isAfter) {
				Call(root,"SchedulingReleases_AddFilter");
				((OpenPmsDental.UI.CheckBox)Get(root,"_checkReleased")).Checked=true;
				Set(root,"_dictReleases",new Dictionary<long,SchedulingRelease>());
			}
			OpenPmsDental.UI.GridOD gridMain=(OpenPmsDental.UI.GridOD)Get(root,"gridMain");
			gridMain.BeginUpdate();
			Call(root,"FillGridColumns");
			gridMain.ListGridRows.Clear();
			string[][] arrayRows=isAfter ? new[] {
				new[] { "Example, Avery","","Call back","DOC1","Crn #3","Options all taken" },
				new[] { "Sample, Jordan","","","DOC1","2 Fillings","Staff - ASAP; mornings only, needs an assistant; Call after 3 pm." },
				new[] { "Test, Riley","","","HYG1","Srp UL","Online until Apr 30" },
			} : new[] {
				new[] { "Example, Avery","","Call back","DOC1","Crn #3","Lab case" },
				new[] { "Sample, Jordan","","","DOC1","2 Fillings","" },
				new[] { "Test, Riley","","","HYG1","Srp UL","" },
			};
			foreach(string[] arrayCells in arrayRows) {
				OpenPmsDental.UI.GridRow gridRow=new OpenPmsDental.UI.GridRow();
				foreach(string cell in arrayCells) {
					gridRow.Cells.Add(cell);
				}
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private static SchedulingRelease MakeSelfRelease() {
			SchedulingRelease schedulingRelease=new SchedulingRelease { ReleaseNum=7,PatNum=4,PlannedAptNum=40,Mode="SelfSchedule",State="Open",ProvNum=3,
				DateEarliest=new DateOnly(2026,3,24),DateLatest=new DateOnly(2026,4,30),OperatoryNums=new List<long> { 1,2 },
				After=new SchedulingReleaseSequence { AptNum=41,MinDays=14,MaxDays=28 },NotePatient="Plan 90 minutes; no need to fast.",
				NoteStaff="Seat with the lab case." };
			schedulingRelease.Windows=new List<SchedulingReleaseWindow> {
				new SchedulingReleaseWindow { DateFrom=new DateOnly(2026,3,24),DateTo=new DateOnly(2026,4,17),Days=new List<string> { "Tuesday","Thursday" },
					Start="08:00",End="12:00" },
				new SchedulingReleaseWindow { DateFrom=new DateOnly(2026,4,20),DateTo=new DateOnly(2026,4,30),Start="13:00",End="17:00" },
			};
			return schedulingRelease;
		}

		private static SchedulingRelease MakeStaffRelease() {
			return new SchedulingRelease { ReleaseNum=8,PatNum=4,PlannedAptNum=40,Mode="StaffSchedule",State="Open",ProvNum=3,
				DateEarliest=new DateOnly(2026,3,3),DateLatest=new DateOnly(2026,3,31),NoteStaff="Call after 3 pm.",
				Preferences=new SchedulingReleasePreferences { Urgency="Asap",PartsOfDay=new List<string> { "Morning" },NeedsAssistant=true } };
		}

		private static object Get(object target,string name) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name);
			return fieldInfo.GetValue(target) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Set(object target,string name,object value) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name);
			fieldInfo.SetValue(target,value);
		}

		private static void Call(object target,string name,params object[] arrayArgs) {
			MethodInfo methodInfo=target.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(target.GetType().Name,name);
			methodInfo.Invoke(target,arrayArgs);
		}
	}
}
