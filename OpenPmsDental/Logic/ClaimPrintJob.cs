// The claims of one print, once their paper is out: each is marked as sent through the OpenPMS API (markClaimsPrinted). What stands in the way for a moment only is tried again in the background, with the
// same key, so that no print is recorded twice; what stays is said once for the whole print (ClaimPrintL). Without the claims area at the API the program marks them in the database, as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	///<summary>A printed claim. Made and changed on the window's thread; only what is asked for the answers and the key comes from the thread that sends.</summary>
	public sealed class ClaimPrintMark {
		public long ClaimNum { get; }
		///<summary>Patient, date of service and carrier, once they are read.</summary>
		public string Name { get; internal set; }
		public bool IsMarked { get; internal set; }
		public bool IsTrying { get; internal set; }
		///<summary>Why it is not marked, for staff.</summary>
		public string Reason { get; internal set; }="";
		internal readonly bool DoAskNextInsurance;
		internal readonly NextInsuranceAnswer NextInsuranceAnswer=new NextInsuranceAnswer(null);
		///<summary>Since its paper is out.</summary>
		internal readonly Stopwatch Stopwatch=Stopwatch.StartNew();
		///<summary>An answer was lost, or the API can't say: it may be marked.</summary>
		internal bool IsInDoubt;
		///<summary>By the question's code and words, so that nobody is asked the same twice.</summary>
		private readonly Dictionary<string,string> _dictionaryAnswers=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly Dictionary<string,string> _dictionaryKeys=new Dictionary<string,string>(StringComparer.Ordinal);

		internal ClaimPrintMark(long claimNum,bool doAskNextInsurance) {
			ClaimNum=claimNum;
			Name=GetNameless(claimNum);
			DoAskNextInsurance=doAskNextInsurance;
		}

		public static string GetNameless(long claimNum) => Lan.g("ClaimL","Claim number")+" "+claimNum;

		internal string? Ask(ApiQuestion apiQuestion,Func<ApiQuestion,string?> funcAsk) {
			string question=apiQuestion.Code+"\n"+apiQuestion.Text;
			return NextInsuranceAnswer.Ask(apiQuestion,x => {
				if(_dictionaryAnswers.TryGetValue(question,out string? answerBefore)) {
					return answerBefore;
				}
				string? answer=funcAsk(x);
				if(answer!=null) {
					_dictionaryAnswers[question]=answer;
				}
				return answer;
			});
		}

		///<summary>The same for the same request: with other answers it is another request.</summary>
		internal string GetKey(IReadOnlyDictionary<string,string>? dictionaryAnswers) {
			string request=dictionaryAnswers==null ? "" : string.Join("\n",dictionaryAnswers.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+"="+x.Value));
			if(!_dictionaryKeys.TryGetValue(request,out string? key)) {
				key=Guid.NewGuid().ToString("N");
				_dictionaryKeys[request]=key;
			}
			return key;
		}

		///<summary>Only once it is known that nothing was recorded.</summary>
		internal void StartAnew() {
			_dictionaryKeys.Clear();
			IsInDoubt=false;
			Reason="";
		}
	}

	public sealed class ClaimPrintJob {
		private const string CodeInProgress="idempotency_in_progress";
		///<summary>So long the API may still be at work on a request that was cut short.</summary>
		public static readonly TimeSpan TimeSpanInProgressMax=TimeSpan.FromSeconds(150);
		private static readonly int[] _arraySecondsRepeat=new[] { 1,2,4 };
		private readonly Func<TimeSpan,Task> _funcDelay;
		private readonly List<ClaimPrintMark> _listMarks=new List<ClaimPrintMark>();
		private readonly List<Task> _listTasks=new List<Task>();
		///<summary>Tests only: whether the claim was recorded as printed in the last seconds, in place of the database.</summary>
		public static Func<long,int,bool>? FuncIsRecordedOverride { get; set; }

		///<summary>funcDelay: tests only.</summary>
		public ClaimPrintJob(Func<TimeSpan,Task>? funcDelay=null) {
			_funcDelay=funcDelay??(x => Task.Delay(x));
		}

		public IReadOnlyList<ClaimPrintMark> ListFailed => _listMarks.FindAll(x => !x.IsMarked && !x.IsTrying);
		public IReadOnlyList<ClaimPrintMark> ListTrying => _listMarks.FindAll(x => x.IsTrying);
		public bool IsTrying => _listMarks.Exists(x => x.IsTrying);

		///<summary>Ends when no claim is being tried any more. Never fails.</summary>
		public async Task WhenTried() {
			while(IsTrying) {
				await Task.WhenAll(_listTasks.ToArray());
			}
		}

		///<summary>After the claim's paper is out. True when it is marked as sent now. False: not (yet); ListFailed has it when nothing more is tried. claimStatus and patNum: as the window has them, else they
		///are read. doAskNextInsurance: false for a claim that is printed from that question.</summary>
		public bool Mark(long claimNum,string? claimStatus=null,long patNum=0,bool doAskNextInsurance=true) {
			ClaimPrintMark claimPrintMark=new ClaimPrintMark(claimNum,doAskNextInsurance);
			bool isServed;
			ApiException? apiExceptionFirst=null;
			try {
				isServed=ApiClaims.IsClaimsAreaServed();
			}
			catch(ApiException ex) {//it is the API's, which does not answer now
				isServed=true;
				apiExceptionFirst=ex;
			}
			if(!isServed) {
				if(claimStatus==null) {
					OpenPmsApiClaimsToSend.RecordClaimPrintedInDb(claimNum);
				}
				else {
					Etranss.SetClaimSentOrPrinted(claimNum,claimStatus,patNum,0,EtransType.ClaimPrinted,0,Security.CurUser?.UserNum??0);
				}
				return true;
			}
			_listMarks.Add(claimPrintMark);
			if(apiExceptionFirst==null) {
				try {
					if(!Send(claimPrintMark,x => ClaimsNextInsurance.FuncAskProgram?.Invoke(x))) {
						Cancelled(claimPrintMark);
						return false;
					}
				}
				catch(ApiException ex) {
					apiExceptionFirst=ex;
				}
			}
			if(apiExceptionFirst==null) {
				Marked(claimPrintMark);
				return true;
			}
			Note(claimPrintMark,apiExceptionFirst);
			if(!claimPrintMark.IsInDoubt && GetWait(apiExceptionFirst,0,TimeSpan.Zero)==null) {
				claimPrintMark.Reason=GetReason(apiExceptionFirst);
				return false;
			}
			Start(claimPrintMark,apiExceptionFirst);
			return claimPrintMark.IsMarked;
		}

		///<summary>The claims of ListFailed once more, in the background. Prints nothing.</summary>
		public void TryAgain() {
			foreach(ClaimPrintMark claimPrintMark in ListFailed) {
				Start(claimPrintMark,null);
			}
		}

		private void Start(ClaimPrintMark claimPrintMark,ApiException? apiException) {
			//First, so that the log has the claim when the program is ended meanwhile
			ApiLog.Write("CLAIMS-MOVE: claim "+claimPrintMark.ClaimNum.ToString(CultureInfo.InvariantCulture)+" was printed and is not marked as sent yet: it is tried again.");
			claimPrintMark.IsTrying=true;
			_listTasks.RemoveAll(x => x.IsCompleted);
			_listTasks.Add(TryOnAsync(claimPrintMark,apiException));
		}

		///<summary>apiException: what the last try met; null for Retry, which reads first whether the print is recorded meanwhile.</summary>
		private async Task TryOnAsync(ClaimPrintMark claimPrintMark,ApiException? apiException) {
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			string? Ask(ApiQuestion apiQuestion) {
				string? answer=null;
				if(synchronizationContext==null) {
					return ClaimsNextInsurance.FuncAskProgram?.Invoke(apiQuestion);
				}
				synchronizationContext.Send(_ => answer=ClaimsNextInsurance.FuncAskProgram?.Invoke(apiQuestion),null);
				return answer;
			}
			try {
				TimeSpan timeSpanInProgress=TimeSpan.Zero;
				int countRepeats=0;
				if(apiException==null) {
					if(await IsRecordedAsync(claimPrintMark)) {
						Marked(claimPrintMark);
						return;
					}
					claimPrintMark.StartAnew();
				}
				while(true) {
					if(apiException!=null) {
						TimeSpan? timeSpanWait=GetWait(apiException,countRepeats,timeSpanInProgress);
						if(timeSpanWait==null) {
							if(claimPrintMark.IsInDoubt && await IsRecordedAsync(claimPrintMark)) {
								Marked(claimPrintMark);
								return;
							}
							claimPrintMark.Reason=GetReason(apiException);
							claimPrintMark.IsTrying=false;
							return;
						}
						if(apiException.Code==CodeInProgress) {
							timeSpanInProgress+=timeSpanWait.Value;
						}
						else {
							countRepeats++;
						}
						await _funcDelay(timeSpanWait.Value);
					}
					bool isSent;
					try {
						isSent=await Task.Run(() => Send(claimPrintMark,Ask));
					}
					catch(ApiException ex) {
						apiException=ex;
						Note(claimPrintMark,ex);
						continue;
					}
					if(isSent) {
						Marked(claimPrintMark);
					}
					else {
						Cancelled(claimPrintMark);
					}
					return;
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//nothing may be lost silently
				FailureLog.Write("Claim "+claimPrintMark.ClaimNum.ToString(CultureInfo.InvariantCulture)+" was printed; marking it as sent failed",ex);
				if(!claimPrintMark.IsMarked) {
					claimPrintMark.Reason=Lan.g("ClaimL","The program had an error.");
				}
				claimPrintMark.IsTrying=false;
			}
		}

		///<summary>False when the user cancelled its question: nothing was marked. Throws ApiException.</summary>
		private static bool Send(ClaimPrintMark claimPrintMark,Func<ApiQuestion,string?> funcAsk) {
			return ApiClaims.MarkClaimsPrinted(new List<long> { claimPrintMark.ClaimNum },claimPrintMark.DoAskNextInsurance,x => claimPrintMark.Ask(x,funcAsk),claimPrintMark.GetKey);
		}

		private static void Marked(ClaimPrintMark claimPrintMark) {
			claimPrintMark.IsMarked=true;
			claimPrintMark.IsTrying=false;
			claimPrintMark.NextInsuranceAnswer.CarryOut();
		}

		private static void Cancelled(ClaimPrintMark claimPrintMark) {
			ApiLog.Write("CLAIMS-MOVE: markClaimsPrinted for claim "+claimPrintMark.ClaimNum.ToString(CultureInfo.InvariantCulture)+" not sent: its question was cancelled.");
			claimPrintMark.Reason=Lan.g("ClaimL","You cancelled the question that was asked.");
			claimPrintMark.IsTrying=false;
		}

		private static void Note(ClaimPrintMark claimPrintMark,ApiException apiException) {
			ApiLog.Write("CLAIMS-MOVE: markClaimsPrinted for claim "+claimPrintMark.ClaimNum.ToString(CultureInfo.InvariantCulture)+" refused: "+apiException.ToLogLine());
			claimPrintMark.IsInDoubt|=apiException.IsMaybeDone || apiException.Code==CodeInProgress;
		}

		private static string GetReason(ApiException apiException) {
			if(apiException.IsRecordBusy) {
				return Lan.g("ClaimL","Someone else is saving this claim right now.");
			}
			if(apiException.IsSaveInDoubt || apiException.Code==CodeInProgress) {
				return Lan.g("ClaimL","It is not known whether this claim was marked as sent.");
			}
			if(IsNoAnswer(apiException)) {
				return Lan.g("ClaimL","The OpenPMS API did not answer.");
			}
			if(IsNotAvailable(apiException)) {
				return Lan.g("ClaimL","The OpenPMS API is not available right now.");
			}
			return ClaimsSendRouted.GetRefusalText(apiException);
		}

		private static async System.Threading.Tasks.Task<bool> IsRecordedAsync(ClaimPrintMark claimPrintMark) {
			long claimNum=claimPrintMark.ClaimNum;
			int seconds=(int)Math.Ceiling(claimPrintMark.Stopwatch.Elapsed.TotalSeconds)+1;
			try {
				if(FuncIsRecordedOverride!=null) {
					return FuncIsRecordedOverride(claimNum,seconds);
				}
				return await Task.Run(() => Etranss.GetClaimNumsSentWithin(new List<long> { claimNum },seconds,EtransType.ClaimPrinted).Count>0);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//then staff look
				FailureLog.Write("Whether the print of claim "+claimNum.ToString(CultureInfo.InvariantCulture)+" is recorded could not be read",ex);
				return false;
			}
		}

		private static bool IsNoAnswer(ApiException apiException) => apiException is ApiUnavailableException && !(apiException is ApiUserLockedException);

		private static bool IsNotAvailable(ApiException apiException) => apiException.Status==502 || apiException.Status==503 || apiException.Status==504;

		///<summary>Null: it is not tried again. countRepeats: how often it was already, without the waits for a request that the API is at work on.</summary>
		private static TimeSpan? GetWait(ApiException apiException,int countRepeats,TimeSpan timeSpanInProgress) {
			if(apiException.Status==409 && apiException.Code==CodeInProgress) {
				return timeSpanInProgress>=TimeSpanInProgressMax ? (TimeSpan?)null : TimeSpan.FromSeconds(Math.Min(30,Math.Max(1,apiException.RetryAfterSeconds??2)));
			}
			if(!apiException.IsRecordBusy && !IsNoAnswer(apiException) && !IsNotAvailable(apiException)) {
				return null;
			}
			return countRepeats>=_arraySecondsRepeat.Length ? (TimeSpan?)null : TimeSpan.FromSeconds(_arraySecondsRepeat[countRepeats]);
		}
	}
}
