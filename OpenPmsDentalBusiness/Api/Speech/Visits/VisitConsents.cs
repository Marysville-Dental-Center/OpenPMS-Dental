// SCRIBE-8 (docs/specs/scribe-orders-documents-visits.md, section 3; scribing.md, section 9; owner, 2026-12-21: "Consent asked once, announced every time"):
// the patient's answer on recording their visits, kept by the OpenPMS API. The newest answer is the one in force. A decline stands whatever became of the
// text since, until a new answer is recorded; an agreement stands for the text it was given to. An answer that cannot be read, or that does not look right,
// is no agreement: nobody is recorded on a doubt. Used by the recording (VisitRecordingFlow) and by the consent line of the patient's Medical window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum VisitConsentState {
		///<summary>The API did not answer, or its answer cannot be used: no recording.</summary>
		Unreachable,
		///<summary>Never asked.</summary>
		Missing,
		///<summary>Agreed, to a text the practice has changed since: asked again.</summary>
		TextChanged,
		Declined,
		Agreed,
	}

	///<summary>What the patient is asked with the text on the screen.</summary>
	public enum VisitConsentAnswer {
		Agreed,
		Declined,
		///<summary>Nothing is recorded: neither an answer nor the visit.</summary>
		NotNow,
	}

	///<summary>The patient's answer in force. Immutable.</summary>
	public sealed class VisitConsent {
		public VisitConsentState State { get; }
		///<summary>The newest answer, null when there is none or it could not be read.</summary>
		public SpeechConsent? Answer { get; }
		///<summary>Why it could not be read or recorded, in staff words; "" otherwise.</summary>
		public string Problem { get; }

		private VisitConsent(VisitConsentState visitConsentState,SpeechConsent? speechConsent,string problem) {
			State=visitConsentState;
			Answer=speechConsent;
			Problem=problem;
		}

		public static VisitConsent Unreachable(string problem) {
			return new VisitConsent(VisitConsentState.Unreachable,null,problem);
		}

		///<summary>The answer in force of what listSpeechConsents gave for patNum. consentVersion: the practice's text now, 0 when it is not known, which no
		///agreement is for.</summary>
		public static VisitConsent FromAnswers(IReadOnlyCollection<SpeechConsent> listConsents,long patNum,int consentVersion) {
			if(listConsents.Any(x => x==null || x.PatNum!=patNum || x.ConsentNum<=0)) {
				return Unreachable(VisitTexts.ConsentUnusable);//another patient's answer must never count
			}
			SpeechConsent? speechConsent=listConsents.OrderByDescending(x => x.ConsentNum).FirstOrDefault();
			if(speechConsent==null) {
				return new VisitConsent(VisitConsentState.Missing,null,"");
			}
			if(!speechConsent.Agreed) {
				return new VisitConsent(VisitConsentState.Declined,speechConsent,"");
			}
			return new VisitConsent(consentVersion>0 && speechConsent.ConsentTextVersion==consentVersion ? VisitConsentState.Agreed : VisitConsentState.TextChanged,
				speechConsent,"");
		}

		///<summary>For the patient's Medical window: "Recording visits: agreed, 12/21/2026 9:41 AM, asked by Jane". userName: of Answer.UserNum, "" when not
		///known.</summary>
		public string GetLine(string userName,CultureInfo cultureInfo,TimeZoneInfo timeZoneInfo) {
			if(State==VisitConsentState.Unreachable) {
				return VisitTexts.ConsentLine+Problem;
			}
			if(Answer==null) {
				return VisitTexts.ConsentLine+"not asked yet";
			}
			string text=State==VisitConsentState.Declined ? "declined" : State==VisitConsentState.Agreed ? "agreed" : "agreed to an earlier text";
			return VisitTexts.ConsentLine+text+", "+TimeZoneInfo.ConvertTime(Answer.DateTimeRecorded,timeZoneInfo).ToString("g",cultureInfo)
				+(userName=="" ? "" : ", asked by "+userName);
		}
	}

	///<summary>Reads and records answers. Never throws an ApiException. Call it on a background thread.</summary>
	public sealed class VisitConsents {
		private readonly SpeechClient _speechClient;
		private readonly Action<string> _actionLog;

		public VisitConsents(SpeechClient speechClient,Action<string>? actionLog=null) {
			_speechClient=speechClient;
			_actionLog=actionLog??ApiLog.Write;
		}

		///<summary>The answer in force now; asked each time, since it may have been recorded on another computer a moment ago.</summary>
		public VisitConsent Read(long patNum,int consentVersion,bool isBackground=false) {
			try {
				return VisitConsent.FromAnswers(Ask(() => _speechClient.ListConsents(patNum,isBackground),isBackground),patNum,consentVersion);
			}
			catch(ApiException ex) {
				_actionLog("Recorded visits: a patient's answer could not be read: "+ex.ToLogLine());
				return VisitConsent.Unreachable(VisitTexts.GetConsentProblem(ex));
			}
		}

		///<summary>A session that was idle past its time-out (while a long text was read, or an hour recorded) is found out by a call: whoever pressed uses the
		///program, so the next call opens one for the same sign-in.</summary>
		private static T Ask<T>(Func<T> funcAsk,bool isBackground) {
			try {
				return funcAsk();
			}
			catch(ApiException ex) when(!isBackground && ApiSession.IsTimedOutException(ex)) {
				return funcAsk();
			}
		}

		///<summary>Records Agreed or Declined to the text of consentVersion, shown just now. isTextChanged: the practice changed the text meanwhile, so
		///nothing was recorded and the new one must be shown. Else Problem of a state Unreachable says why nothing was.</summary>
		public VisitConsent Record(long patNum,bool isAgreed,int consentVersion,out bool isTextChanged) {
			isTextChanged=false;
			if(consentVersion<=0) {
				return VisitConsent.Unreachable(VisitTexts.ConsentUnusable);
			}
			try {
				SpeechConsent speechConsent=Ask(() => _speechClient.RecordConsent(patNum,isAgreed,consentVersion),isBackground:false);
				if(speechConsent.Agreed!=isAgreed) {
					_actionLog("Recorded visits: the answer recorded is not the one given.");
					return VisitConsent.Unreachable(VisitTexts.ConsentUnusable);
				}
				return VisitConsent.FromAnswers(new[] { speechConsent },patNum,consentVersion);
			}
			catch(ApiException ex) {
				_actionLog("Recorded visits: a patient's answer could not be recorded: "+ex.ToLogLine());
				isTextChanged=ex.Code==SpeechClient.CodeConsentTextChanged;
				return VisitConsent.Unreachable(isTextChanged ? VisitTexts.ConsentTextChanged : VisitTexts.GetConsentProblem(ex));
			}
		}
	}
}
