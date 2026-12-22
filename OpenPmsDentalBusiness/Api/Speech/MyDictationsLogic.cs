// SCRIBE-1 (docs/specs/scribe-1-dictation.md, section 5): My dictations without a window: the toolbar's count, the rows with their words and buttons,
// whose dictations the Show list offers, and when the jobs are read again. The patient's name and the place's words are looked up by the window's own
// functions when a row is made; nothing here keeps or logs them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>One row of My dictations: a job, or a recording kept on this computer that was never sent (UnsentId).</summary>
	public sealed class MyDictationRow {
		///<summary>0 for a recording never sent.</summary>
		public long JobNum { get; internal set; }
		///<summary>DictationUnsent.Id, "" for a job.</summary>
		public string UnsentId { get; internal set; }="";
		public SpeechJob Job { get; internal set; }=new SpeechJob();
		public DictationTarget Target { get; internal set; }=new DictationTarget(DictationPlaceKind.Unknown,0,0);
		public string Patient { get; internal set; }="";
		public string Where { get; internal set; }="";
		public string Recorded { get; internal set; }="";
		public string Length { get; internal set; }="";
		public string State { get; internal set; }="";
		///<summary>"Deleted on 12/28 if not reviewed", from 2 days before; "" until then.</summary>
		public string Deleted { get; internal set; }="";
		public bool CanOpen { get; internal set; }
		public bool CanCopyText { get; internal set; }
		public bool CanRetry { get; internal set; }
		public bool CanThrowAway { get; internal set; }
	}

	///<summary>An entry of the Show list: 0 for Mine, else a provider the user may review for.</summary>
	public sealed class MyDictationsShow {
		public long ProvNum { get; }
		public string Text { get; }

		public MyDictationsShow(long provNum,string text) {
			ProvNum=provNum;
			Text=text;
		}
	}

	public static class MyDictationsLogic {
		public const string TextMine="Mine";
		///<summary>While the event stream is down the jobs are read this often.</summary>
		public static readonly TimeSpan ReadEvery=TimeSpan.FromMinutes(1);
		private static readonly TimeSpan _deletedNear=TimeSpan.FromDays(2);

		///<summary>Whether a job is the user's: they recorded it, or they are the provider who spoke (an assistant was signed in).</summary>
		public static bool IsMine(SpeechJob speechJob,long userNum,long provNumUser) {
			return speechJob.AuthorUserNum==userNum || (provNumUser>0 && speechJob.ProvNum==provNumUser);
		}

		///<summary>The toolbar's number: the user's jobs Ready or Failed, without those whose note is saved and whose accept is still on its way
		///(DictationOutbox.GetAccepts).</summary>
		public static int GetCount(IEnumerable<SpeechJob> listJobs,long userNum,long provNumUser,ICollection<long> listJobNumsAccepted) {
			return listJobs.Count(x => (x.State==SpeechJobStates.Ready || x.State==SpeechJobStates.Failed) && IsMine(x,userNum,provNumUser)
				&& !listJobNumsAccepted.Contains(x.JobNum));
		}

		///<summary>"Dictations (3)", "Dictations" with none.</summary>
		public static string GetToolbarText(int count) {
			return count<=0 ? "Dictations" : "Dictations ("+(count>99 ? "99+" : count.ToString(CultureInfo.CurrentCulture))+")";
		}

		///<summary>The rows of the recordings never sent (DictationOutbox.GetUnsent), the newest first; they are the user's own, so they are listed under
		///Mine only, above the jobs: nobody else can send them.</summary>
		public static List<MyDictationRow> GetUnsentRows(IEnumerable<DictationUnsent> listUnsent,int retentionDays,Func<long,string> funcPatientName,
			Func<DictationTarget,string> funcWhere,DateTimeOffset dateTimeNow,TimeZoneInfo timeZoneInfo,CultureInfo culture)
		{
			List<MyDictationRow> listRows=new List<MyDictationRow>();
			foreach(DictationUnsent dictationUnsent in listUnsent.OrderByDescending(x => x.DateTimeCreated)) {
				DictationTarget dictationTarget=dictationUnsent.GetTarget();
				string where=funcWhere(dictationTarget);
				listRows.Add(new MyDictationRow {
					UnsentId=dictationUnsent.Id,Target=dictationTarget,
					Patient=funcPatientName(dictationUnsent.PatNum),
					Where=where!="" ? where : DictationTexts.GetWhere(DictationPlaceKind.Unknown,"","",DateTime.MinValue,culture,true),
					Recorded=TimeZoneInfo.ConvertTime(dictationUnsent.DateTimeCreated,timeZoneInfo).DateTime.ToString("g",culture),
					Length=dictationUnsent.Seconds<=0 ? "" : DictationTexts.FormatLength(ODTimeSpan.FromSeconds(dictationUnsent.Seconds)),
					State=DictationTexts.StateNotSent,
					Deleted=GetDeletedText(dictationUnsent.DateTimeCreated.AddDays(retentionDays),dateTimeNow,timeZoneInfo,culture,"sent"),
					CanOpen=true,
					CanRetry=true,
					CanThrowAway=true,
				});
			}
			return listRows;
		}

		///<summary>Mine, then the providers the practice lets the user review for (listSpeechReviewAssistants), by name. The user's own is Mine.</summary>
		public static List<MyDictationsShow> GetShowList(IEnumerable<SpeechReviewAssistant> listAssistants,long userNum,long provNumUser,
			Func<long,string> funcProviderName)
		{
			List<MyDictationsShow> listShow=listAssistants.Where(x => x.UserNum==userNum).SelectMany(x => x.ProvNums).Distinct()
				.Where(x => x>0 && x!=provNumUser).Select(x => new MyDictationsShow(x,funcProviderName(x)))
				.OrderBy(x => x.Text,StringComparer.CurrentCultureIgnoreCase).ToList();
			listShow.Insert(0,new MyDictationsShow(0,TextMine));
			return listShow;
		}

		///<summary>The rows, the newest first: the open jobs of provNumShow (0: Mine). funcPatientName and funcWhere: the names staff know, made by the
		///window (funcWhere from the target's keys; "" for a record deleted since, shown as DictationTexts.GetWhere of Unknown). timeZoneInfo: the
		///computer's.</summary>
		public static List<MyDictationRow> GetRows(IEnumerable<SpeechJob> listJobs,long provNumShow,long userNum,long provNumUser,
			ICollection<long> listJobNumsAccepted,Func<long,string> funcPatientName,Func<DictationTarget,string> funcWhere,DateTimeOffset dateTimeNow,
			TimeZoneInfo timeZoneInfo,CultureInfo culture)
		{
			List<MyDictationRow> listRows=new List<MyDictationRow>();
			foreach(SpeechJob speechJob in listJobs.OrderByDescending(x => x.DateTimeCreated).ThenByDescending(x => x.JobNum)) {
				bool isShown=provNumShow==0 ? IsMine(speechJob,userNum,provNumUser) : speechJob.ProvNum==provNumShow;
				if(!isShown || SpeechJobStates.IsClosed(speechJob.State) || listJobNumsAccepted.Contains(speechJob.JobNum)) {
					continue;
				}
				DictationTarget dictationTarget=DictationTarget.FromJob(speechJob);
				bool isVisit=VisitNoteReview.IsVisit(speechJob);
				DateTime dateTimeRecorded=isVisit ? VisitRecorded.Get(speechJob,timeZoneInfo) : TimeZoneInfo.ConvertTime(speechJob.DateTimeCreated,timeZoneInfo).DateTime;
				string where=isVisit ? VisitTexts.GetWhere(dateTimeRecorded,culture,isShort:true) : funcWhere(dictationTarget);
				bool isReady=speechJob.State==SpeechJobStates.Ready;
				bool isFailed=speechJob.State==SpeechJobStates.Failed;
				listRows.Add(new MyDictationRow {
					JobNum=speechJob.JobNum,Job=speechJob,Target=dictationTarget,
					Patient=funcPatientName(speechJob.PatNum),
					Where=where!="" ? where : DictationTexts.GetWhere(DictationPlaceKind.Unknown,"","",DateTime.MinValue,culture,true),
					Recorded=dateTimeRecorded.ToString("g",culture),
					Length=speechJob.AudioSeconds==null ? "" : DictationTexts.FormatLength(ODTimeSpan.FromSeconds((double)speechJob.AudioSeconds.Value)),
					State=DictationTexts.GetState(speechJob),
					Deleted=GetDeletedText(speechJob,dateTimeNow,timeZoneInfo,culture),
					CanOpen=true,
					CanCopyText=isReady && !isVisit,//SCRIBE-8: only a note that was reviewed leaves its window, never what was said
					CanRetry=isFailed && DictationTexts.GetFailure(speechJob.Failure?.Reason).CanRetry,
					CanThrowAway=isReady || isFailed,
				});
			}
			return listRows;
		}

		public static string GetDeletedText(SpeechJob speechJob,DateTimeOffset dateTimeNow,TimeZoneInfo timeZoneInfo,CultureInfo culture) {
			return speechJob.DateTimeExpires.Year<1880 ? "" : GetDeletedText(speechJob.DateTimeExpires,dateTimeNow,timeZoneInfo,culture,"reviewed");
		}

		private static string GetDeletedText(DateTimeOffset dateTimeDeleted,DateTimeOffset dateTimeNow,TimeZoneInfo timeZoneInfo,CultureInfo culture,
			string todo)
		{
			if(dateTimeDeleted-dateTimeNow>_deletedNear) {
				return "";
			}
			DateTime date=TimeZoneInfo.ConvertTime(dateTimeDeleted,timeZoneInfo).DateTime;
			return "Deleted on "+DictationTexts.FormatDate(date,culture,true)+" if not "+todo;
		}

		///<summary>Whether the minute's timer reads the jobs now: at first, and each minute while the event stream is down (its events ask otherwise).
		///</summary>
		public static bool IsReadDue(DateTimeOffset? dateTimeLastRead,DateTimeOffset dateTimeNow,bool isStreamConnected) {
			return dateTimeLastRead==null || (!isStreamConnected && dateTimeNow-dateTimeLastRead.Value>=ReadEvery);
		}
	}
}
