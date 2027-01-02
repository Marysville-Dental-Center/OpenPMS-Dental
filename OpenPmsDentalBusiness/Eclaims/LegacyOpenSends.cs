// LEGACY-SEND, slice LS-6 (docs/specs/legacy-claims-sending.md, sections 6.5 and 8.3): the claims that the program is sending, or of which nobody knows whether they went, as Insurance Claims and Edit
// Claim show them, and a person's word on them ("It Went Out", "It Did Not Go Out"). Only for a practice whose claims the OpenPMS API keeps while the program sends; nothing is asked anywhere else.
// Apart from the windows, so that every text and state is tested without one.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>A claim of a send that is still open.</summary>
	public sealed class LegacyOpenClaim {
		public long ClaimNum { get; set; }
		///<summary>Claims with the same number went in one batch.</summary>
		public long LegacySendNum { get; set; }
		///<summary>Nobody knows whether it went. False: it is being sent.</summary>
		public bool IsUnknown { get; set; }
		///<summary>By the practice's clock.</summary>
		public DateTime DateTimeBegun { get; set; }
		///<summary>Until when the OpenPMS API awaits the result, by the practice's clock.</summary>
		public DateTime DateTimeExpected { get; set; }
		public long UserNum { get; set; }
		public string UserName { get; set; }="";
		public string ComputerName { get; set; }="";

		///<summary>The same user on the same computer: the send was cut short here, or this very person knows.</summary>
		public bool IsOwn(long userNum,string computerName) {
			return UserNum==userNum && string.Equals(ComputerName.Trim(),computerName.Trim(),StringComparison.OrdinalIgnoreCase);
		}
	}

	public static class LegacyOpenSends {
		#region The texts
		public const string TextWentOut="It Went Out";
		public const string TextDidNotGoOut="It Did Not Go Out";
		public const string TextWaitReading="Asking the OpenPMS API what became of the claims...";
		public const string TextNotAnswering="The OpenPMS API does not answer, so no claim was sent or printed. Try again in a minute.";
		public const string TextNotAnsweringSettle="The OpenPMS API does not answer, so nothing was changed. Try again in a minute.";
		public const string TextKnownMeanwhile="What became of the claims is known by now. Look at them again.";
		public const string TextStopped="These claims are not sent or printed now:";
		public const string TextHowToSettle="Find out from the payer or the clearinghouse whether they went out. Then right-click them in Insurance Claims and click It Went Out or It Did Not Go Out.";
		public const string TextOthersStay="The other claims stay selected: click again for them.";
		public const string TextRunning="These claims are being sent right now, so what became of them is not known yet:";
		public const string TextRunningThen="Wait for the result. If none comes, they are shown as claims that may have been sent.";
		public const string TextSameFile="Other claims went in the same file:";
		public const string TextSameFileThen="Is the answer the same for them?";
		public const string TextQuestionNotSent="Check with the payer or the clearinghouse first. A claim that is not listed there may still have arrived. If a claim did go out, it will reach the payer twice when it is sent again.";
		public const string TextQuestionNotSentOne="Did the payer or the clearinghouse say that they do not have it?";
		public const string TextQuestionNotSentMany="Did the payer or the clearinghouse say that they do not have any of them?";
		public const string TextCountsAsSent="So it counts as sent, and there is nothing more to do.";
		#endregion The texts

		///<summary>The API's events after which the open claims may be others: a send begun, sent, not sent or not known, on any computer.</summary>
		public static IReadOnlyList<string> ListEventTypes { get; }=new[] { "claim.updated","claim.sent" };

		///<summary>Whether anything of this is shown: from the two rows of the setting on this computer and the practice's region, without asking the API. False when they could not be read.</summary>
		public static bool IsUsed() {
			try {
				return ApiClaims.HasProgramSends();
			}
			catch(ApiAreaUnavailableException) {//the window shows nothing more than before; a send or a print asks the setting itself, and says so
				return false;
			}
		}

		///<summary>The claims still open, by their number. claimNum: only that claim's send, with the other claims of it; 0 for all. isBackground: the window asks by itself; else what a send cut short on
		///this computer left is told first, for it may say what became of these very claims. Throws ApiException. Not on the window's thread.</summary>
		public static Dictionary<long,LegacyOpenClaim> Read(bool isBackground,long claimNum=0) {
			ILegacySendApi legacySendApi=LegacySender.MakeApi(isBackground);
			if(!isBackground) {
				LegacySendRecovery.RunLeft(legacySendApi,LegacySender.MakeJournal());
			}
			return Make(legacySendApi.ListOpen(claimNum));
		}

		///<summary>For a window that asks by itself: null, and a line in the log, when the API did not answer. The window keeps what it shows.</summary>
		public static Dictionary<long,LegacyOpenClaim>? ReadInBackground(long claimNum=0) {
			try {
				return Read(isBackground:true,claimNum);
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: the open sends were not read: "+ex.ToLogLine());
				return null;
			}
		}

		public static Dictionary<long,LegacyOpenClaim> Make(IEnumerable<LegacyClaimSend> enumerableLegacyClaimSends) {
			Dictionary<long,LegacyOpenClaim> dictOpen=new Dictionary<long,LegacyOpenClaim>();
			foreach(LegacyClaimSend legacyClaimSend in enumerableLegacyClaimSends) {
				foreach(LegacyClaimSendClaimsItem item in legacyClaimSend.Claims) {
					if(item.State!=LegacyFinish.StateSending && item.State!=LegacyFinish.StateUnknown) {
						continue;//what became of this one is known
					}
					dictOpen.TryAdd(item.ClaimNum,new LegacyOpenClaim { ClaimNum=item.ClaimNum,LegacySendNum=legacyClaimSend.LegacySendNum,IsUnknown=item.State==LegacyFinish.StateUnknown,
						DateTimeBegun=PracticeClock.FromApi(legacyClaimSend.DateTimeBegun),DateTimeExpected=PracticeClock.FromApi(legacyClaimSend.DateTimeExpected),UserNum=legacyClaimSend.UserNum,
						UserName=legacyClaimSend.UserName??"",ComputerName=legacyClaimSend.ComputerName });
				}
			}
			return dictOpen;
		}

		///<summary>READS-RD6: of one claim, from getClaimEdit's answer. Null: none, or what became of it is known.</summary>
		public static LegacyOpenClaim? MakeOfClaim(long claimNum,ClaimLegacySend? claimLegacySend) {
			if(claimLegacySend==null || (claimLegacySend.State!=LegacyFinish.StateSending && claimLegacySend.State!=LegacyFinish.StateUnknown)) {
				return null;
			}
			return new LegacyOpenClaim { ClaimNum=claimNum,LegacySendNum=claimLegacySend.LegacySendNum,IsUnknown=claimLegacySend.State==LegacyFinish.StateUnknown,
				DateTimeBegun=PracticeClock.FromApi(claimLegacySend.DateTimeBegun),DateTimeExpected=PracticeClock.FromApi(claimLegacySend.DateTimeExpected),UserNum=claimLegacySend.UserNum,
				UserName=claimLegacySend.UserName??"",ComputerName=claimLegacySend.ComputerName };
		}

		///<summary>Whether both say the same of the same claims: then a window has nothing new to show.</summary>
		public static bool IsSame(IReadOnlyDictionary<long,LegacyOpenClaim> dictOpen,IReadOnlyDictionary<long,LegacyOpenClaim> dictOpenOther) {
			return dictOpen.Count==dictOpenOther.Count && dictOpen.Values.All(x => dictOpenOther.TryGetValue(x.ClaimNum,out LegacyOpenClaim? legacyOpenClaim)
				&& legacyOpenClaim.LegacySendNum==x.LegacySendNum && legacyOpenClaim.IsUnknown==x.IsUnknown);
		}

		///<summary>What Insurance Claims (Missing Info) and Edit Claim (Delivery) show on the claim. dateToday: the time alone is enough for a send of today.</summary>
		public static string GetStateText(LegacyOpenClaim legacyOpenClaim,DateTime dateToday) {
			if(legacyOpenClaim.IsUnknown) {
				return Lans.g("Eclaims","May have been sent")+" ("+legacyOpenClaim.DateTimeBegun.ToString("g",CultureInfo.CurrentCulture)+"). "+Lans.g("Eclaims","Settle it before sending again.");
			}
			return Lans.g("Eclaims","Being sent since")+" "+legacyOpenClaim.DateTimeBegun.ToString(legacyOpenClaim.DateTimeBegun.Date==dateToday.Date ? "t" : "g",CultureInfo.CurrentCulture)
				+(legacyOpenClaim.UserName=="" ? "" : " "+Lans.g("Eclaims","by")+" "+legacyOpenClaim.UserName)
				+(legacyOpenClaim.ComputerName=="" ? "" : " "+Lans.g("Eclaims","on")+" "+legacyOpenClaim.ComputerName);
		}

		///<summary>Why these claims are not sent or printed now, and what to do. isOthersStay: the window keeps the other claims selected.</summary>
		public static string GetStoppedText(List<LegacyOpenClaim> listLegacyOpenClaims,DateTime dateToday,bool isOthersStay=false) {
			return Lans.g("Eclaims",TextStopped)+"\r\n\r\n"+GetLines(listLegacyOpenClaims,dateToday)
				+(listLegacyOpenClaims.Any(x => x.IsUnknown) ? "\r\n\r\n"+Lans.g("Eclaims",TextHowToSettle) : "")
				+(isOthersStay ? "\r\n\r\n"+Lans.g("Eclaims",TextOthersStay) : "");
		}

		///<summary>The claims as staff know them, those of one state together.</summary>
		internal static string GetLines(List<LegacyOpenClaim> listLegacyOpenClaims,DateTime dateToday) {
			return string.Join("\r\n\r\n",listLegacyOpenClaims.GroupBy(x => GetStateText(x,dateToday)).Select(x => x.Key+"\r\n"+LegacySender.GetClaimNames(x.Select(y => y.ClaimNum).ToList())));
		}
	}

	///<summary>A person's word on claims that may have gone (settleLegacyClaimSend). The questions, the messages and the waiting are the window's.</summary>
	public sealed class LegacySettler {
		private const int QUESTIONS_MAX=10;
		private readonly ILegacySendApi _legacySendApi;
		private readonly long _userNum;
		private readonly string _computerName;
		private readonly Action<string> _actionShow;
		private readonly Func<string,bool> _funcAskWarning;
		private readonly Func<string,bool?> _funcAskSame;
		private readonly Action<string,Action> _actionRunWaiting;

		///<summary>funcAskWarning: Yes or No, with No as the default. funcAskSame: Yes, No, or null for Cancel. actionRunWaiting runs what may take long beside a progress window, and lets what it threw
		///go on.</summary>
		public LegacySettler(ILegacySendApi legacySendApi,long userNum,string computerName,Action<string> actionShow,Func<string,bool> funcAskWarning,Func<string,bool?> funcAskSame,
			Action<string,Action> actionRunWaiting)
		{
			_legacySendApi=legacySendApi;
			_userNum=userNum;
			_computerName=computerName;
			_actionShow=actionShow;
			_funcAskWarning=funcAskWarning;
			_funcAskSame=funcAskSame;
			_actionRunWaiting=actionRunWaiting;
		}

		///<summary>For the windows, with this computer's API, user and name.</summary>
		public static LegacySettler ForThisComputer(Action<string> actionShow,Func<string,bool> funcAskWarning,Func<string,bool?> funcAskSame,Action<string,Action> actionRunWaiting) {
			return new LegacySettler(LegacySender.MakeApi(isBackground:false),Security.CurUser.UserNum,CodeBase.ODEnvironment.MachineName,actionShow,funcAskWarning,funcAskSame,actionRunWaiting);
		}

		///<summary>Says of the claims that they went, or that they did not. dictOpen: as just read. True when the claims have to be shown anew; false when nothing was changed.</summary>
		public bool Settle(IReadOnlyDictionary<long,LegacyOpenClaim> dictOpen,List<long> listClaimNums,bool isSent,DateTime dateToday) {
			List<LegacyOpenClaim> listChosen=dictOpen.Values.Where(x => listClaimNums.Contains(x.ClaimNum)).ToList();
			if(listChosen.Count==0) {
				_actionShow(Lans.g("Eclaims",LegacyOpenSends.TextKnownMeanwhile));
				return true;
			}
			List<LegacyOpenClaim> listRunning=listChosen.FindAll(x => !x.IsUnknown && !x.IsOwn(_userNum,_computerName));
			if(listRunning.Count>0) {
				_actionShow(Lans.g("Eclaims",LegacyOpenSends.TextRunning)+"\r\n"+LegacyOpenSends.GetLines(listRunning,dateToday)+"\r\n\r\n"+Lans.g("Eclaims",LegacyOpenSends.TextRunningThen));
				return false;
			}
			List<LegacyOpenClaim> listSameFile=dictOpen.Values.Where(x => !listChosen.Contains(x) && listChosen.Any(y => y.LegacySendNum==x.LegacySendNum)).ToList();
			if(listSameFile.Count>0) {
				bool? isSame=_funcAskSame(Lans.g("Eclaims",LegacyOpenSends.TextSameFile)+"\r\n"+LegacySender.GetClaimNames(listSameFile.Select(x => x.ClaimNum).ToList())+"\r\n\r\n"
					+Lans.g("Eclaims",LegacyOpenSends.TextSameFileThen));
				if(isSame==null) {
					return false;
				}
				if(isSame==true) {
					listChosen.AddRange(listSameFile);
				}
			}
			if(!isSent && !_funcAskWarning(LegacySender.GetClaimNames(listChosen.Select(x => x.ClaimNum).ToList())+"\r\n\r\n"+Lans.g("Eclaims",LegacyOpenSends.TextQuestionNotSent)+"\r\n\r\n"
				+Lans.g("Eclaims",listChosen.Count==1 ? LegacyOpenSends.TextQuestionNotSentOne : LegacyOpenSends.TextQuestionNotSentMany)))
			{
				return false;
			}
			foreach(IGrouping<long,LegacyOpenClaim> grouping in listChosen.GroupBy(x => x.LegacySendNum)) {
				if(!SettleSend(grouping.Key,grouping.Select(x => x.ClaimNum).ToList(),isSent)) {
					break;
				}
			}
			return true;
		}

		///<summary>False when the others are not asked for: staff cancelled the API's question, or it does not answer.</summary>
		private bool SettleSend(long legacySendNum,List<long> listClaimNums,bool isSent) {
			try {
				return ClaimsNextInsurance.SendAsking(funcAskUsed => SettleAnswering(legacySendNum,listClaimNums,isSent,funcAskUsed))!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: settleLegacyClaimSend: "+ex.ToLogLine());
				if(ex is ApiUnavailableException || LegacyFinish.IsBusy(ex)) {
					_actionShow(ex.GetNoAnswerText(Lans.g("Eclaims",LegacyOpenSends.TextNotAnsweringSettle)));
					return false;
				}
				string text=LegacySender.GetRefusalText(ex);
				if(!isSent && ex.Status==409 && ex.Code==ApiClaims.CodeSendSettled && IsSentByNow(legacySendNum,listClaimNums)) {
					text+="\r\n\r\n"+Lans.g("Eclaims",LegacyOpenSends.TextCountsAsSent);
				}
				_actionShow(text);
				return true;
			}
		}

		///<summary>The API's questions are asked between two waits, never beside the progress window. Null when one was cancelled: nothing is settled.</summary>
		private LegacyClaimSend? SettleAnswering(long legacySendNum,List<long> listClaimNums,bool isSent,Func<ApiQuestion,string?> funcAsk) {
			Dictionary<string,string> dictAnswers=new Dictionary<string,string>(StringComparer.Ordinal);
			for(int i=0;i<=QUESTIONS_MAX;i++) {
				ApiQuestion? apiQuestionOpen=null;
				LegacyClaimSend? legacyClaimSend=null;
				_actionRunWaiting(Lans.g("Eclaims",LegacySender.TextWaitTelling),() => legacyClaimSend=LegacyFinish.WhileBusy(() => _legacySendApi.Settle(legacySendNum,isSent,_computerName,x => {
					if(dictAnswers.TryGetValue(x.Code,out string? answerGiven)) {
						return answerGiven;
					}
					apiQuestionOpen=x;
					return null;
				},listClaimNums)));
				if(legacyClaimSend!=null || apiQuestionOpen==null) {
					return legacyClaimSend;
				}
				string? answer=funcAsk(apiQuestionOpen);
				if(answer==null) {
					return null;
				}
				dictAnswers[apiQuestionOpen.Code]=answer;
			}
			return null;
		}

		///<summary>The clearinghouse or the payer has the claims, or somebody said meanwhile that they went.</summary>
		private bool IsSentByNow(long legacySendNum,List<long> listClaimNums) {
			try {
				LegacyClaimSend legacyClaimSend=null!;
				_actionRunWaiting(Lans.g("Eclaims",LegacySender.TextWaitAsking),() => legacyClaimSend=_legacySendApi.Get(legacySendNum));
				return legacyClaimSend.Claims.Where(x => listClaimNums.Contains(x.ClaimNum)).All(x => x.State==LegacyFinish.StateSent);
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: a settled send was not read: "+ex.ToLogLine());
				return false;
			}
		}
	}
}
