// CH-INTERVENE (docs/specs/clearinghouse-followups.md, section 6): a payer's site needs a person. The OpenPMS API raises a NeedsPerson workflow
// alert whose Resource is /clearinghouse/interventions/{n}; the Workflow window's Alerts tab offers Respond... for it, which opens Payer Site Needs
// a Person. This class recognises the alert, reads the intervention and answers it with exactly one of a code, Done or Dismiss (one key per
// intervention, so a retry replays). Kept out of the window so it is testable without one. The code is passed to the API once: never logged,
// never kept (the window clears its box). The prompt is the API's text, shown as text and bounded.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>How staff answer an intervention: the code (or other answer) the site asked for, done on the site, or dismissed.</summary>
	public enum InterventionAnswer {
		Response,
		Done,
		Dismiss,
	}

	///<summary>An intervention as Payer Site Needs a Person shows it.</summary>
	public sealed class InterventionView {
		public long InterventionNum;
		public string PayerName="";
		public string Prompt="";
		public string Waiting="";
		public string Expires="";
		public bool ExpectsResponse;
		public bool IsOpen;
		///<summary>Why it cannot be answered any more ("" while it is open).</summary>
		public string Closed="";
	}

	public static class OpenPmsApiInterventions {
		public const int MaxResponseLength=100;
		public const int MaxPromptLength=500;
		public const string StateOpen="Open";
		public const string MessageCodeRequired="Please enter what the payer's site asked for (at most 100 characters).";
		public const string MessageAskDismiss="Dismiss this request? The waiting work goes another way (by fax or mail) or is tried again later.";
		public const string MessageAnswered="The answer was sent; the waiting work goes on.";
		public const string MessageDismissed="The request was dismissed.";
		private static readonly Regex _regexResource=new Regex(@"^(?:/api/v1)?/clearinghouse/interventions/([1-9][0-9]{0,18})$",RegexOptions.CultureInvariant);

		///<summary>The intervention an alert is about, by its Resource only (/clearinghouse/interventions/{n}); 0 when it is about something else.
		///</summary>
		public static long GetInterventionNum(string? resource) {
			if(string.IsNullOrEmpty(resource) || resource.Length>80) {
				return 0;
			}
			Match match=_regexResource.Match(resource);
			if(!match.Success || !long.TryParse(match.Groups[1].Value,NumberStyles.None,CultureInfo.InvariantCulture,out long interventionNum)) {
				return 0;
			}
			return interventionNum;
		}

		///<summary>The key of an intervention's answer (opms-int{InterventionNum}): it is answered once, so a retry after a dropped connection
		///replays the first answer.</summary>
		public static string MakeKey(long interventionNum) {
			return "opms-int"+interventionNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>A code staff typed is sent when, trimmed, it is 1 to 100 characters with no control character; otherwise it is refused whole.
		///</summary>
		public static bool IsResponseValid(string response) {
			string text=response.Trim();
			return text!="" && text.Length<=MaxResponseLength && !text.Any(char.IsControl);
		}

		///<summary>The intervention as the window shows it; payerName from the API's payer ("" when it could not be read). now: the local time.</summary>
		public static InterventionView GetView(ClearinghouseIntervention clearinghouseIntervention,string payerName,DateTimeOffset now) {
			InterventionView interventionView=new InterventionView();
			interventionView.InterventionNum=clearinghouseIntervention.InterventionNum;
			interventionView.PayerName=Bound(payerName,100);
			interventionView.Prompt=Bound(clearinghouseIntervention.Prompt,MaxPromptLength);
			int waiting=Math.Max(0,clearinghouseIntervention.WaitingItems??0);
			interventionView.Waiting=waiting==0 ? "Nothing is waiting on it." : waiting==1 ? "1 piece of work waits on it."
				: waiting.ToString(CultureInfo.InvariantCulture)+" pieces of work wait on it.";
			if(clearinghouseIntervention.DateTimeExpires!=null) {
				DateTimeOffset dateTimeExpires=clearinghouseIntervention.DateTimeExpires.Value;
				interventionView.Expires=dateTimeExpires<=now ? "It has expired."
					: "It expires at "+Api.PracticeClock.FromApi(dateTimeExpires).ToString("g",CultureInfo.CurrentCulture)+".";
			}
			interventionView.ExpectsResponse=clearinghouseIntervention.ExpectsResponse==true;
			interventionView.IsOpen=clearinghouseIntervention.State==StateOpen
				&& (clearinghouseIntervention.DateTimeExpires==null || clearinghouseIntervention.DateTimeExpires.Value>now);
			if(!interventionView.IsOpen) {
				interventionView.Closed=clearinghouseIntervention.State switch {
					"Answered" => "This request was already answered.",
					"Done" => "This request was already done on the payer's site.",
					"Dismissed" => "This request was dismissed.",
					_ => "This request has expired.",
				};
			}
			return interventionView;
		}

		///<summary>Text from the API, shown as text: control characters dropped, cut at max characters.</summary>
		private static string Bound(string text,int max) {
			string clean=new string(text.Where(x => !char.IsControl(x)).ToArray()).Trim();
			return clean.Length<=max ? clean : clean.Substring(0,max);
		}

		///<summary>Reads the intervention and its payer's name. True with the view; otherwise false with what to tell staff.</summary>
		public static bool Load(ClearinghouseApiClient clearinghouseApiClient,long interventionNum,DateTimeOffset now,out InterventionView? interventionView,
			out string message)
		{
			interventionView=null;
			message="";
			try {
				ClearinghouseIntervention clearinghouseIntervention=clearinghouseApiClient.GetIntervention(interventionNum);
				string payerName="";
				if(clearinghouseIntervention.PayerNum>0) {
					try {
						payerName=clearinghouseApiClient.GetPayer(clearinghouseIntervention.PayerNum.Value).Value?.Name??"";
					}
					catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
						ApiLog.Write("CH-INTERVENE: the payer of intervention "+interventionNum.ToString(CultureInfo.InvariantCulture)+" could not be read.");
					}
				}
				interventionView=GetView(clearinghouseIntervention,payerName,now);
				return true;
			}
			catch(ApiException ex) {
				message=ex.Message;
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			return false;
		}

		///<summary>Answers the intervention with one of the three (response: the code, for InterventionAnswer.Response only; refused whole unless
		///IsResponseValid). actionLog: where its log line goes (the API log by default). True when the API took it; otherwise false with what to tell staff (409: answered, dismissed or expired meanwhile; 503: the
		///site worker cannot be reached and the request stays open), in the API's words. The log gets the intervention's number and the kind of
		///answer, never the code.</summary>
		public static bool Respond(ClearinghouseApiClient clearinghouseApiClient,long interventionNum,InterventionAnswer interventionAnswer,string response,
			out string message,Action<string>? actionLog=null)
		{
			Action<string> actionLogUsed=actionLog??ApiLog.Write;
			message="";
			if(interventionAnswer==InterventionAnswer.Response && !IsResponseValid(response)) {
				message=MessageCodeRequired;
				return false;
			}
			RespondClearinghouseInterventionRequest request=new RespondClearinghouseInterventionRequest();
			switch(interventionAnswer) {
				case InterventionAnswer.Response:
					request.Response=response.Trim();
					break;
				case InterventionAnswer.Done:
					request.Done=true;
					break;
				default:
					request.Dismiss=true;
					break;
			}
			string number=interventionNum.ToString(CultureInfo.InvariantCulture);
			try {
				clearinghouseApiClient.RespondIntervention(interventionNum,request,MakeKey(interventionNum));
				actionLogUsed("CH-INTERVENE: intervention "+number+" answered ("+interventionAnswer+").");
				return true;
			}
			catch(ApiException ex) {
				message=ex.Message;//409 and 503: the API's words
			}
			catch(ClearinghouseApiNotServedException ex) {
				message=ex.Message;
			}
			finally {
				request.Response=null;
			}
			actionLogUsed("CH-INTERVENE: intervention "+number+" not answered ("+interventionAnswer+").");
			return false;
		}
	}
}
