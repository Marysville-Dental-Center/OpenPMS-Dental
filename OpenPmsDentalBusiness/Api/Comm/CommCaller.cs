// CRM-3b: who is calling (docs/specs/crm.md, sections 13.3, 13.7 and 13.10): the band of the incoming-call notice and the softphone window
// from the API's match (CallerViewBuilder), the live call an answered call is (LiveCallPick), this workstation's line text
// (SoftphoneLineTextBuilder), and the adapters the softphone takes for a sign-in (ApiCallerLookup, ApiSoftphoneLineSource). Everything the
// API answers is untrusted text: cleaned and cut. Nothing of a number, a name or a match is logged (IDs, counts and states only).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDentalBusiness.Api.Comm {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	///<summary>What the band may offer and how it names people (13.3, 13.6).</summary>
	public sealed class CallerViewOptions {
		///<summary>Add and open: createCommContact served, and the user may add contacts.</summary>
		public bool CanAddContact { get; set; }
		///<summary>Whether the program's database has a chart: a PatNum it does not have is shown without Open chart (and logged by its PatNum).
		///Null: every chart is taken as there.</summary>
		public Func<long,bool>? FuncPatientExists { get; set; }
		///<summary>A user's name by UserNum ("Assigned to <user>"); "" when unknown.</summary>
		public Func<long,string> FuncUserName { get; set; }=x => "";
		///<summary>An outgoing call placed from this chart: when the match lists it, the band shows that patient alone.</summary>
		public long PatNumPreferred { get; set; }
		public Action<string> ActionLog { get; set; }=x => { };
	}

	public static class CallerViewBuilder {
		///<summary>The band of 13.3's table from a match (the words are CRM-1b's, 12.10).</summary>
		public static CallerView Build(CommPhoneMatch commPhoneMatch,CallerViewOptions callerViewOptions) {
			string phone=CallerView.Clean(commPhoneMatch.Phone,32);
			if(commPhoneMatch.IsPracticeLine) {
				return new CallerView(CallerViewState.PracticeLine,new[] { new CallerLine(CallerView.TextPracticeLine,CallerLineStyle.Message) },phone:phone);
			}
			if(string.IsNullOrWhiteSpace(commPhoneMatch.Phone)) {
				return CallerView.Message(CallerViewState.NotANumber,CallerView.TextNotANumber);
			}
			List<CommPhoneMatchPatientsItem> listPatients=(commPhoneMatch.Patients??new List<CommPhoneMatchPatientsItem>()).Where(x => x!=null && x.PatNum>0).ToList();
			List<CommPhoneMatchBusinessesItem> listBusinesses=(commPhoneMatch.Businesses??new List<CommPhoneMatchBusinessesItem>()).Where(x => x!=null).ToList();
			CommContact? commContact=commPhoneMatch.Contact;
			long contactNum=commContact?.ContactNum??0;
			if(callerViewOptions.PatNumPreferred>0 && listPatients.Any(x => x.PatNum==callerViewOptions.PatNumPreferred)) {
				listPatients=listPatients.Where(x => x.PatNum==callerViewOptions.PatNumPreferred).Take(1).ToList();
				listBusinesses.Clear();
			}
			if(listPatients.Count==1 && listBusinesses.Count==0) {
				CommPhoneMatchPatientsItem patient=listPatients[0];
				List<CallerLine> listLines=new List<CallerLine>();
				string name=CallerView.Clean(patient.Name);
				listLines.Add(new CallerLine(name,CallerLineStyle.Name));
				string detail="Patient, "+FieldText(patient.PhoneField);
				if(patient.HasUpcomingAppointment==true) {
					detail+=". Has an appointment booked";
				}
				listLines.Add(new CallerLine(detail,CallerLineStyle.Detail));
				if(commContact!=null) {
					string crm="In the CRM: "+CallerView.Clean(CommFormat.StatusText(commContact),40);
					string inbox=InboxText(commContact);
					listLines.Add(new CallerLine(inbox=="" ? crm : crm+". "+inbox,CallerLineStyle.Detail));
				}
				return new CallerView(CallerViewState.Matched,listLines,patNum:PatNumToOpen(patient.PatNum,callerViewOptions),contactNum:contactNum,phone:phone,
					name:name);
			}
			if(listPatients.Count>=2 || listPatients.Count==1 && listBusinesses.Count>0) {//several patients, or patients and businesses (13.3)
				List<CallerListRow> listRows=new List<CallerListRow>();
				foreach(CommPhoneMatchPatientsItem patient in listPatients) {
					listRows.Add(new CallerListRow(CallerView.Clean(patient.Name)+", "+FieldText(patient.PhoneField),PatNumToOpen(patient.PatNum,callerViewOptions)));
				}
				foreach(CommPhoneMatchBusinessesItem business in listBusinesses) {
					listRows.Add(new CallerListRow(BusinessText(business),0));
				}
				if(listRows.Count>CallerView.MaxLines) {
					int countMore=listRows.Count-(CallerView.MaxLines-1);
					listRows=listRows.Take(CallerView.MaxLines-1).ToList();
					listRows.Add(new CallerListRow(countMore.ToString(CultureInfo.InvariantCulture)+" more...",0,countMore));
				}
				return new CallerView(CallerViewState.Matched,listRows:listRows,contactNum:contactNum,phone:phone);
			}
			if(commContact!=null) {
				List<CallerLine> listLines=new List<CallerLine>();
				string name=ContactText(commContact);
				listLines.Add(new CallerLine(name,CallerLineStyle.Name));
				string status=CallerView.Clean(CommFormat.StatusText(commContact),60);
				if(commContact.AssignedUserNum>0) {
					string user=CallerView.Clean(callerViewOptions.FuncUserName(commContact.AssignedUserNum!.Value),40);
					if(user!="") {
						status+=(status=="" ? "" : ". ")+"Assigned to "+user;
					}
				}
				if(status!="" && commContact.Stage!="Spam") {//a Spam contact says "Marked spam" below instead
					listLines.Add(new CallerLine(status,CallerLineStyle.Detail));
				}
				if(commContact.Stage=="Spam") {
					listLines.Add(new CallerLine("Marked spam",CallerLineStyle.Danger));
				}
				else {
					string inbox=InboxText(commContact);
					if(inbox!="") {
						listLines.Add(new CallerLine(inbox,CallerLineStyle.Detail));
					}
				}
				return new CallerView(CallerViewState.Matched,listLines,contactNum:contactNum,phone:phone,name:name);
			}
			if(listBusinesses.Count>0) {
				return new CallerView(CallerViewState.Matched,listBusinesses.Select(x => new CallerLine(BusinessText(x),CallerLineStyle.Message)),phone:phone,
					name:CallerView.Clean(listBusinesses[0].Name));
			}
			return new CallerView(CallerViewState.NoMatch,new[] { new CallerLine(CallerView.TextNewNumber,CallerLineStyle.Name),
				new CallerLine(CallerView.TextNewNumberDetail,CallerLineStyle.Detail) },isAddAndOpen:callerViewOptions.CanAddContact,phone:phone);
		}

		///<summary>Which of the chart's numbers it is: "home phone", "work phone", "mobile phone".</summary>
		public static string FieldText(string? phoneField) {
			switch(phoneField) {
				case "HmPhone": return "home phone";
				case "WkPhone": return "work phone";
				case "WirelessPhone": return "mobile phone";
				default: return "phone";
			}
		}

		public static string BusinessText(CommPhoneMatchBusinessesItem business) {
			string kind;
			switch(business.Kind) {
				case "Carrier": kind="Insurance carrier"; break;
				case "Referral": kind="Referral"; break;
				case "Pharmacy": kind="Pharmacy"; break;
				default: kind="Business"; break;
			}
			return kind+": "+CallerView.Clean(business.Name);
		}

		///<summary>A contact's name (12.10: "Caller ID: NAME" when it has only the phone system's caller name).</summary>
		public static string ContactText(CommContact commContact) {
			if(!string.IsNullOrWhiteSpace(commContact.DisplayName)) {
				return CallerView.Clean(commContact.DisplayName);
			}
			if(!string.IsNullOrWhiteSpace(commContact.CallerName)) {
				return "Caller ID: "+CallerView.Clean(commContact.CallerName);
			}
			return CommFormat.FormatPhone(commContact.Phone);
		}

		///<summary>"In the inbox: Missed call, Voicemail" for the contact's open inbox items; "" for none.</summary>
		public static string InboxText(CommContact commContact) {
			List<string> listReasons=(commContact.OpenInboxReasons??new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x))
				.Select(x => CallerView.Clean(CommFormat.InboxReasonText(x),40)).Distinct().Take(4).ToList();
			return listReasons.Count==0 ? "" : "In the inbox: "+string.Join(", ",listReasons);
		}

		private static long PatNumToOpen(long patNum,CallerViewOptions callerViewOptions) {
			if(callerViewOptions.FuncPatientExists==null || callerViewOptions.FuncPatientExists(patNum)) {
				return patNum;
			}
			callerViewOptions.ActionLog("Softphone: the OpenPMS API named PatNum "+patNum.ToString(CultureInfo.InvariantCulture)
				+", which this database does not have; it is shown without Open chart.");
			return 0;
		}
	}

	///<summary>The phone system's ringing call that this softphone answered (13.5): the live calls still ringing, or answered by nobody named yet,
	///whose number is the caller's. Exactly one, or none (two hidden callers at once, live calls off or stale).</summary>
	public static class LiveCallPick {
		public static CommLiveCall? Pick(IEnumerable<CommLiveCall> listLiveCalls,string phone) {
			string digits=Digits(phone);
			List<CommLiveCall> listCandidates=listLiveCalls.Where(x => x!=null && (x.State=="Ringing" || x.State=="Answered" && x.AnsweredByUserNum==null))
				.Where(x => digits=="" ? Digits(x.Phone)=="" : IsSameNumber(Digits(x.Phone),digits)).ToList();
			return listCandidates.Count==1 ? listCandidates[0] : null;
		}

		///<summary>Two numbers are the same when their digits are, or both have at least 10 digits and their last 10 are (+1 555 555 0123 is
		///5555550123).</summary>
		public static bool IsSameNumber(string digitsA,string digitsB) {
			if(digitsA=="" || digitsB=="") {
				return false;
			}
			if(digitsA==digitsB) {
				return true;
			}
			return digitsA.Length>=10 && digitsB.Length>=10 && digitsA.Substring(digitsA.Length-10)==digitsB.Substring(digitsB.Length-10);
		}

		public static string Digits(string? text) {
			return new string((text??"").Where(x => x>='0' && x<='9').Take(32).ToArray());
		}
	}

	///<summary>The softphone window's line row (13.7) from this workstation's softphone record and the practice's lines.</summary>
	public static class SoftphoneLineTextBuilder {
		///<summary>"Front desk, extension 201 · calls out on Main line (555) 555-0100, and 1 more"; a line that is not Ok adds "· Main line: not
		///registered" and the row shows as a warning. Null when the record gives nothing to show (the account line stays).</summary>
		public static SoftphoneLineText? Build(CommSoftphone commSoftphone,IEnumerable<CommLine> listLines) {
			string displayName=CallerView.Clean(commSoftphone.DisplayName);
			string extension=CallerView.Clean(commSoftphone.Extension,20);
			string text;
			if(displayName!="" && extension!="") {
				text=displayName+", extension "+extension;
			}
			else if(extension!="") {
				text="Extension "+extension;
			}
			else {
				text=displayName;
			}
			List<long> listLineNums=commSoftphone.LineNums??new List<long>();
			List<CommLine> listOurs=listLineNums.Select(x => listLines.FirstOrDefault(y => y!=null && y.LineNum==x)).Where(x => x!=null).Select(x => x!).ToList();
			List<CommLine> listCallers=listOurs.Where(x => x.CanCall).ToList();
			if(listCallers.Count>0) {
				string callsOut=(text=="" ? "Calls out on " : "calls out on ")+LineName(listCallers[0]);
				if(listCallers.Count>1) {
					callsOut+=", and "+(listCallers.Count-1).ToString(CultureInfo.CurrentCulture)+" more";
				}
				text=text=="" ? callsOut : text+" · "+callsOut;
			}
			CommLine? commLineDown=listOurs.FirstOrDefault(x => x.State!="Ok");
			if(commLineDown!=null) {
				string detail=CallerView.Clean(commLineDown.StateDetail);
				string warning=CallerView.Clean(commLineDown.Name)+": "+(detail=="" ? "not working" : detail);
				text=text=="" ? warning : text+" · "+warning;
			}
			if(text=="") {
				return null;
			}
			return new SoftphoneLineText(text,commLineDown!=null);
		}

		private static string LineName(CommLine commLine) {
			string name=CallerView.Clean(commLine.Name);
			string number=CommFormat.FormatPhone(CallerView.Clean(commLine.PhoneNumber,32));
			return name=="" ? number : name+" "+number;
		}
	}

	///<summary>Who is calling, through the sign-in's CRM session (13.2): no request unless the CRM is there for the user with Match served; the
	///lookup is one request with its own 3-second limit. Made by CrmHost for each sign-in.</summary>
	public sealed class ApiCallerLookup:ICallerLookup {
		private readonly CrmSession _crmSession;
		private readonly Func<long,bool>? _funcPatientExists;
		private readonly Func<long,string> _funcUserName;
		private readonly Action<string> _actionLog;
		private int _isFailing;
		private int _isForbiddenLogged;

		public ApiCallerLookup(CrmSession crmSession,Func<long,bool>? funcPatientExists,Func<long,string>? funcUserName,Action<string>? actionLog) {
			_crmSession=crmSession;
			_funcPatientExists=funcPatientExists;
			_funcUserName=funcUserName??(x => "");
			_actionLog=actionLog??(x => { });
		}

		private bool IsServed => _crmSession.Permissions.IsServed(ApiOperations.MatchCommPhoneNumber);

		public CallerView GetInitialView(string number) {
			if(_crmSession.State!=CrmState.Available && _crmSession.State!=CrmState.Unavailable && _crmSession.State!=CrmState.Ended) {
				return CallerView.None;
			}
			if(_crmSession.State==CrmState.Available && !IsServed) {
				return CallerView.None;
			}
			if(LiveCallPick.Digits(number)=="") {
				return CallerView.NoCallerId;//no request is sent for a hidden number
			}
			if(_crmSession.State!=CrmState.Available || !_crmSession.IsApiAnswering) {
				return CallerView.Unavailable;
			}
			return CallerView.LookingUp;
		}

		public System.Threading.Tasks.Task<CallerView> LookupAsync(string number,long patNumPreferred,CancellationToken cancellationToken) {
			if(GetInitialView(number).State!=CallerViewState.LookingUp) {
				return System.Threading.Tasks.Task.FromResult(GetInitialView(number));
			}
			return Task.Run(() => Lookup(number,patNumPreferred),cancellationToken);
		}

		private CallerView Lookup(string number,long patNumPreferred) {
			try {
				CommPhoneMatch commPhoneMatch=_crmSession.Client.MatchPhone(number,SoftphoneService.LookupTimeout);
				if(Interlocked.Exchange(ref _isFailing,0)==1) {
					_actionLog("Softphone: the caller lookup answers again.");
				}
				CallerViewOptions callerViewOptions=new CallerViewOptions {
					CanAddContact=_crmSession.Permissions.CanAddContact,
					FuncPatientExists=_funcPatientExists,
					FuncUserName=_funcUserName,
					PatNumPreferred=patNumPreferred,
					ActionLog=_actionLog,
				};
				CallerView callerView=CallerViewBuilder.Build(commPhoneMatch,callerViewOptions);
				_actionLog("Softphone: caller lookup: "+callerView.State+", patients "+commPhoneMatch.Patients.Count.ToString(CultureInfo.InvariantCulture)
					+", businesses "+commPhoneMatch.Businesses.Count.ToString(CultureInfo.InvariantCulture)+", contact "
					+(commPhoneMatch.Contact==null ? "none" : commPhoneMatch.Contact.ContactNum.ToString(CultureInfo.InvariantCulture))+".");
				return callerView;
			}
			catch(ApiForbiddenException ex) {
				if(Interlocked.Exchange(ref _isForbiddenLogged,1)==0) {
					_actionLog("Softphone: the caller lookup was refused: "+ex.ToLogLine());
				}
				return CallerView.NotAllowed;
			}
			catch(ApiException ex) {
				if(Interlocked.Exchange(ref _isFailing,1)==0) {
					_actionLog("Softphone: the caller lookup failed: "+ex.ToLogLine());//once until it answers again
				}
				if(ex.Status==403) {
					return CallerView.NotAllowed;
				}
				return ex is ApiUnavailableException && ex.Message.Contains("did not answer within") ? CallerView.TimedOut : CallerView.Unavailable;
			}
		}
	}

	///<summary>This workstation's line (13.7): getCommSoftphone for its ComputerNum and listCommLines for the lines it names, read through the
	///sign-in's session at most once a minute. Null (CRM-3a's account line) without a session, without a record (404) or on an error (logged once).
	///</summary>
	public sealed class ApiSoftphoneLineSource:ISoftphoneLineSource {
		public static readonly TimeSpan CacheTime=TimeSpan.FromMinutes(1);
		public static readonly TimeSpan ReadTimeout=TimeSpan.FromSeconds(5);
		private readonly CrmSession _crmSession;
		private readonly Func<long> _funcComputerNum;
		private readonly Action<string> _actionLog;
		private readonly TimeProvider _timeProvider;
		private readonly object _lock=new object();
		private SoftphoneLineText? _softphoneLineTextLast;
		private long _timestampRead;
		private bool _isRead;
		private bool _isFailing;

		public ApiSoftphoneLineSource(CrmSession crmSession,Func<long> funcComputerNum,Action<string>? actionLog,TimeProvider? timeProvider=null) {
			_crmSession=crmSession;
			_funcComputerNum=funcComputerNum;
			_actionLog=actionLog??(x => { });
			_timeProvider=timeProvider??TimeProvider.System;
		}

		public System.Threading.Tasks.Task<SoftphoneLineText?> GetLineTextAsync(CancellationToken cancellationToken) {
			lock(_lock) {
				if(_isRead && _timeProvider.GetElapsedTime(_timestampRead)<CacheTime) {
					return System.Threading.Tasks.Task.FromResult(_softphoneLineTextLast);
				}
			}
			if(_crmSession.State!=CrmState.Available || !_crmSession.IsApiAnswering || !_crmSession.Permissions.IsServed(ApiOperations.GetCommSoftphone)) {
				return System.Threading.Tasks.Task.FromResult<SoftphoneLineText?>(null);
			}
			long computerNum=_funcComputerNum();
			if(computerNum<=0) {
				return System.Threading.Tasks.Task.FromResult<SoftphoneLineText?>(null);
			}
			return Task.Run(() => Read(computerNum),cancellationToken);
		}

		private SoftphoneLineText? Read(long computerNum) {
			SoftphoneLineText? softphoneLineText=null;
			try {
				CommSoftphone? commSoftphone=_crmSession.Client.GetSoftphone(computerNum,ReadTimeout);
				if(commSoftphone!=null) {
					List<CommLine> listLines=_crmSession.Permissions.CanReadLines && (commSoftphone.LineNums?.Count??0)>0 ? _crmSession.Client.ListLines()
						: new List<CommLine>();
					softphoneLineText=SoftphoneLineTextBuilder.Build(commSoftphone,listLines);
				}
				_isFailing=false;
			}
			catch(ApiException ex) {
				if(!_isFailing) {
					_actionLog("Softphone: this workstation's line could not be read: "+ex.ToLogLine());
				}
				_isFailing=true;
				return null;
			}
			lock(_lock) {
				_softphoneLineTextLast=softphoneLineText;
				_timestampRead=_timeProvider.GetTimestamp();
				_isRead=true;
			}
			return softphoneLineText;
		}
	}
}
