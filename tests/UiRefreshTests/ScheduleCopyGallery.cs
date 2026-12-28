// The schedule copy (docs/specs/schedule-copy.md) as FitGallery draws it, with fictional patients: the list (state schedulecopy-list), without the names of allergies and problems (schedulecopy-noalerts), when the schedule
// is back (schedulecopy-back), the log-on window with its button (schedulecopy-logon), and the settings' page (schedulecopy-settings, and schedulecopy-settingsbefore without the group). Nothing is read from a database, a file or the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;

namespace UiRefreshTests {
	public static class ScheduleCopyGallery {
		public const string WINDOW="OpenPmsDental.FormScheduleCopy";
		public const string WINDOW_LOGON="OpenPmsDental.FormLogOn";
		public const string WINDOW_SETTINGS="OpenPmsDental.UserControlApptGeneral";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		///<summary>Monday, December 28.</summary>
		private static readonly DateTime _day=new DateTime(2026,12,28);

		public static bool IsState(string window,string state) {
			return (window==WINDOW || window==WINDOW_LOGON || window==WINDOW_SETTINGS) && state.StartsWith("schedulecopy-",StringComparison.Ordinal);
		}

		private static T Get<T>(object owner,string field) where T:class {
			return owner.GetType().GetField(field,FLAGS)?.GetValue(owner) as T??throw new InvalidOperationException("No "+field+" in "+owner.GetType().Name);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			if(window==WINDOW_SETTINGS) {
				Get<Control>(root,"groupBoxScheduleCopy").Visible=state!="schedulecopy-settingsbefore";
				return;
			}
			Form form=root as Form??root.FindForm()??throw new InvalidOperationException(window+" has no form.");
			if(window==WINDOW_LOGON) {
				Control butScheduleCopy=Get<Control>(form,"butScheduleCopy");
				butScheduleCopy.Text=ScheduleCopyTexts.GetButton(_day.AddHours(10).AddMinutes(42),_day);
				butScheduleCopy.Visible=true;
				Get<Control>(form,"labelScheduleCopy").Visible=true;
				return;
			}
			void Set(string field,object value) {
				form.GetType().GetField(field,FLAGS)!.SetValue(form,value);
			}
			Set("_scheduleCopy",MakeCopy(state=="schedulecopy-noalerts"));
			Set("_actionUse",(Action<ScheduleCopyUseKind,DateTime>)((scheduleCopyUseKind,date) => { }));
			Set("_funcIsBack",(Func<bool>)(() => state=="schedulecopy-back"));
			Set("_isScheduleBehind",true);
			Set("_timerBack",new Timer());//the window was built without its constructor
			Set("_funcGetNow",(Func<DateTime>)(() => _day.AddHours(11)));
			form.GetType().GetMethod("FormScheduleCopy_Load",FLAGS)!.Invoke(form,new object[] { form,EventArgs.Empty });
			Get<Timer>(form,"_timerBack").Stop();
		}

		private static ScheduleCopy MakeCopy(bool isWithoutAlerts) {
			ScheduleCopyAlertList list(ScheduleCopyAlertWord scheduleCopyAlertWord,params string[] arrayNames) {
				return new ScheduleCopyAlertList { Word=scheduleCopyAlertWord,Items=arrayNames.Select(x => x.Split('|')).Select(x => new ScheduleCopyAlert { Name=x[0],Reaction=x.Length>1 ? x[1] : "" }).ToList() };
			}
			ScheduleCopyEntry make(double hour,int minutes,string operatory,int order,string provider,string name,string phone,string procedures,string confirmation,ScheduleCopyAlertList listAllergies,
				ScheduleCopyAlertList listProblems,string medUrgNote="",bool isPremed=false,string note="",string status="Scheduled",int days=0)
			{
				return new ScheduleCopyEntry { Time=_day.AddDays(days).AddHours(hour),Minutes=minutes,Operatory=operatory,OperatoryOrder=order,Provider=provider,PatientName=name,PatNum=1000+(int)(hour*10)+order,
					Birthdate=new DateTime(1950+(int)(hour*4),order+2,(int)hour+3),WirelessPhone=phone,HmPhone=order==1 ? "(555) 555-0140" : "",Procedures=procedures,Status=status,Confirmation=confirmation,MedUrgNote=medUrgNote,
					IsPremed=isPremed,Note=note,HasMedicalAlert=listAllergies.Items.Count+listProblems.Items.Count>0,
					Alerts=isWithoutAlerts ? null : new ScheduleCopyAlerts { Allergies=listAllergies,Problems=listProblems } };
			}
			ScheduleCopyAlertList none=list(ScheduleCopyAlertWord.None);
			ScheduleCopyAlertList notEntered=list(ScheduleCopyAlertWord.NotEntered);
			return new ScheduleCopy { CopiedAt=_day.AddHours(10).AddMinutes(42),UserNum=1,SignedInAt=_day.AddHours(8),Days=new List<ScheduleCopyDay> {
				new ScheduleCopyDay { Date=_day,Entries=new List<ScheduleCopyEntry> {
					make(8,60,"Op 1",1,"DocS","Sample, Jordan","(555) 555-0101","#30-MOD Comp","Arrived",list(ScheduleCopyAlertWord.Listed,"Penicillin|hives","Latex"),list(ScheduleCopyAlertWord.Listed,"Asthma"),status:"Complete"),
					make(9.5,90,"Op 1",1,"DocS","Fictional, Alexandria","(555) 555-0102","#14 Crown Prep, Core","Confirmed",none,none,note:"Running late, call when the chair is free."),
					make(13,40,"Op 1",1,"DocS","Example, Pat","(555) 555-0103","LimEx, PA","Unconfirmed",notEntered,notEntered,note:"New patient"),
					make(8,60,"Hyg 1",2,"HygT, DocS","Sample, Robin","(555) 555-0104","PerEx, Pro, 4BW","Confirmed",list(ScheduleCopyAlertWord.NoneActive),list(ScheduleCopyAlertWord.Listed,"Artificial heart valve","Diabetes"),
						medUrgNote:"Antibiotics one hour before.",isPremed:true),
					make(10,60,"Hyg 1",2,"HygT","Doe, Casey","(555) 555-0105","PerEx, Pro","E-mailed",list(ScheduleCopyAlertWord.Listed,""),none),
				} },
				new ScheduleCopyDay { Date=_day.AddDays(1),Entries=new List<ScheduleCopyEntry>() } } };
		}
	}
}
