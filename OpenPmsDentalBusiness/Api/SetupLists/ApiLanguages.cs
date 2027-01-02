// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 3.11 and 7): languages through the OpenPMS API: the phrases shown for the first time, collected and
// sent together, their deletion, and the translations of a message or an eForm field.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class ApiLanguages {
		///<summary>The most phrases one request takes.</summary>
		public const int PhrasesMax=500;

		public static void AddPhrases(IEnumerable<Language> enumerableLanguages) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.CreateLanguages) { Body=new CreateLanguagesRequest { Items=enumerableLanguages
				.Select(x => new CreateLanguagesRequestItemsItem { ClassType=x.ClassType,English=x.English }).ToList() },IsBackground=true });
		}

		///<summary>By class and English text; more than one request takes go in several.</summary>
		public static void DeletePhrases(string classType,List<string> listEnglish) {
			foreach(string[] arrayEnglish in listEnglish.Chunk(PhrasesMax)) {
				SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteLanguages) { Body=new DeleteLanguagesRequest { Items=arrayEnglish
					.Select(x => new DeleteLanguagesRequestItemsItem { ClassType=classType,English=x }).ToList() } });
			}
		}

		///<summary>The translation of a message kept as a preference; an empty one is kept. translationOld: as the window showed it, "" for none; null when that is not known.</summary>
		public static void SetPrefTranslation(string prefName,string language,string translation,string? translationOld=null) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.SetLanguagePat) { Body=new SetLanguagePatRequest { PrefName=prefName,Language=language,
				Translation=translation??"",TranslationOld=Rows.ChangedWhole.IsAsReadCompared() ? translationOld : null } });
		}

		///<summary>The translation of an eForm's field; an empty one deletes it. translationOld: as for SetPrefTranslation.</summary>
		public static void SetEFormFieldTranslation(long eFormFieldDefNum,string language,string translation,string? translationOld=null) {
			SetupListCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.SetLanguagePat) { Body=new SetLanguagePatRequest { EFormFieldDefNum=eFormFieldDefNum,Language=language,
				Translation=translation??"",TranslationOld=Rows.ChangedWhole.IsAsReadCompared() ? translationOld : null } });
		}
	}

	///<summary>Phrases shown for the first time on their way to the API: showing one returns at once, and they are sent together a while later. Those that cannot be
	///sent now (nobody signed in, the API away) wait; those the API refuses are logged by their number and dropped. Thread-safe.</summary>
	public sealed class PhraseQueue {
		public static readonly TimeSpan Interval=TimeSpan.FromSeconds(30);
		///<summary>More than the program has: a queue that cannot be sent never grows without end.</summary>
		private const int COUNT_MAX=50000;
		private readonly object _lock=new object();
		private readonly List<Language> _listLanguages=new List<Language>();
		private readonly TimeProvider _timeProvider;
		private System.Threading.ITimer? _iTimer;
		private bool _isSending;

		public PhraseQueue(TimeProvider? timeProvider=null) {
			_timeProvider=timeProvider??TimeProvider.System;
		}

		public void Add(Language language) {
			lock(_lock) {
				if(_listLanguages.Count>=COUNT_MAX) {
					return;
				}
				_listLanguages.Add(language);
				_iTimer??=_timeProvider.CreateTimer(x => Send(),null,Interval,Interval);
			}
		}

		///<summary>Sends what waits, on the timer's thread. The tests call it themselves.</summary>
		public void Send() {
			lock(_lock) {
				if(_isSending) {
					return;
				}
				_isSending=true;
			}
			try {
				while(true) {
					List<Language> listLanguages;
					lock(_lock) {
						listLanguages=_listLanguages.Take(ApiLanguages.PhrasesMax).ToList();
						if(listLanguages.Count==0) {
							_iTimer?.Dispose();//until the next phrase
							_iTimer=null;
							return;
						}
					}
					try {
						if(SetupListCalls.IsRouted()) {
							ApiLanguages.AddPhrases(listLanguages);
						}
					}
					catch(ApiException ex) when(ex.Status==0 || ex.Status==401) {
						return;//They wait for the next time, without a line for every half minute.
					}
					catch(ApiException ex) {
						ApiLog.Write("MA-ROUTE-1: "+listLanguages.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)+" phrases were not added: "+ex.ToLogLine());
					}
					catch(Exception ex) when(!(ex is OutOfMemoryException)) {//on the timer's thread, where nobody else catches it
						ApiLog.Write("MA-ROUTE-1: phrases were not added: "+ex.GetType().Name);
					}
					lock(_lock) {
						_listLanguages.RemoveRange(0,listLanguages.Count);
					}
				}
			}
			finally {
				lock(_lock) {
					_isSending=false;
				}
			}
		}

		///<summary>The phrases waiting, for the tests.</summary>
		public int CountQueued() {
			lock(_lock) {
				return _listLanguages.Count;
			}
		}
	}
}
