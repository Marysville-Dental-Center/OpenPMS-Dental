// READS-SETUP (docs/port-notes/READS-SETUP.md): the code systems (SNOMED CT, LOINC, RxNorm, ICD-10, CPT, HCPCS) through the OpenPMS API. All are alike: a code is asked for by itself, several codes in one
// call, and a search by one word. What a window shows beyond that is picked out here, so that it finds the same codes as before.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	internal static class CodeSystemReads {
		///<summary>Of the words that the service searches for.</summary>
		public const int SearchLengthMax=255;

		///<summary>What this thread has asked while somebody remembers; null else.</summary>
		[ThreadStatic]
		private static Dictionary<(Type,string),TableBase?>? _dictRemembered;
		///<summary>With it: the lists that were read whole.</summary>
		[ThreadStatic]
		private static Dictionary<Type,object>? _dictListsRemembered;

		///<summary>READS-CLINICAL: until it is disposed, this thread asks for each code once, also for one that does not exist: for a document that names the same codes in several places.</summary>
		public static IDisposable Remember() {
			Dictionary<(Type,string),TableBase?>? dictBefore=_dictRemembered;
			Dictionary<Type,object>? dictListsBefore=_dictListsRemembered;
			_dictRemembered??=new Dictionary<(Type,string),TableBase?>();
			_dictListsRemembered??=new Dictionary<Type,object>();
			return new Remembering(() => {
				_dictRemembered=dictBefore;
				_dictListsRemembered=dictListsBefore;
			});
		}

		private sealed class Remembering:IDisposable {
			private readonly Action _action;

			public Remembering(Action action) {
				_action=action;
			}

			public void Dispose() {
				_action();
			}
		}

		///<summary>Asks for all of them in one call, for the calls of GetByCode that follow. Nothing while nobody remembers.</summary>
		public static void Prepare<T>(IEnumerable<string?> codes,Func<List<string>,ApiRowFilter<T>> funcFilter,Func<T,string> funcCode) where T:TableBase {
			Dictionary<(Type,string),TableBase?>? dictRemembered=_dictRemembered;
			if(dictRemembered==null) {
				return;
			}
			List<string> listCodes=Clean(codes).Distinct(StringComparer.Ordinal).Where(x => !dictRemembered.ContainsKey((typeof(T),x))).ToList();
			if(listCodes.Count==0) {
				return;
			}
			List<T> listRows=GetByCodes(listCodes,funcFilter);
			listCodes.ForEach(x => dictRemembered[(typeof(T),x)]=listRows.Find(y => DatabaseText.IsSame(funcCode(y),x)));
		}

		///<summary>For a short list whose service has no question for several codes, and for the patient's problems in a document: read whole, once while somebody remembers. Null while nobody does.</summary>
		public static List<T>? GetWholeIfRemembering<T>(Func<List<T>> funcRead) where T:TableBase {
			Dictionary<Type,object>? dictLists=_dictListsRemembered;
			if(dictLists==null) {
				return null;
			}
			if(!dictLists.TryGetValue(typeof(T),out object? listRows)) {
				listRows=funcRead();
				dictLists[typeof(T)]=listRows;
			}
			return (List<T>)listRows;
		}

		///<summary>The first row of the code; null when there is none, or no code.</summary>
		public static T? GetByCode<T>(string? code,Func<string,ApiRowFilter<T>> funcFilter) where T:TableBase {
			string? codeClean=_dictRemembered==null ? null : Clean(new[] { code }).FirstOrDefault();
			if(codeClean!=null && _dictRemembered!.TryGetValue((typeof(T),codeClean),out TableBase? row)) {
				return (T?)row;
			}
			T? rowRead=GetAllOfCode(code,funcFilter).FirstOrDefault();
			if(codeClean!=null) {
				_dictRemembered![(typeof(T),codeClean)]=rowRead;
			}
			return rowRead;
		}

		public static List<T> GetAllOfCode<T>(string? code,Func<string,ApiRowFilter<T>> funcFilter) where T:TableBase {
			return Clean(new[] { code }).SelectMany(x => ApiRows.List(funcFilter(x))).ToList();
		}

		public static List<T> GetByCodes<T>(IEnumerable<string?> codes,Func<List<string>,ApiRowFilter<T>> funcFilter) where T:TableBase {
			return ApiRows.List(funcFilter(Clean(codes)));
		}

		///<summary>What no stored code can be is not asked for: nothing, a blank in front, a comma.</summary>
		private static List<string> Clean(IEnumerable<string?> codes) {
			return codes.Select(x => (x??"").TrimEnd()).Where(x => x!="" && !char.IsWhiteSpace(x[0]) && !x.Contains(',')).ToList();
		}

		///<summary>The rows that funcIsShown lets through, among those with this text in the code or the description. No text: every row. rowsMax: no more
		///than so many are read, where the service's answer needs no picking.</summary>
		public static List<T> Search<T>(string text,Func<T,bool> funcIsShown,int rowsMax=int.MaxValue) where T:TableBase {
			string search=text.Trim();
			search=search.Substring(0,Math.Min(search.Length,SearchLengthMax));
			ApiRowFilter<T>? apiRowFilter=search=="" ? null : new SearchFilter<T> { Search=search };
			return ApiRows.List(apiRowFilter,search==text ? rowsMax : int.MaxValue).Where(funcIsShown).ToList();
		}

		///<summary>The rows that have every word in the code or the description. The longest word is asked for.</summary>
		public static List<T> SearchWords<T>(string text,Func<T,string> funcCode,Func<T,string> funcDescription,Func<T,long> funcKey) where T:TableBase {
			string[] arrayWords=text.Split(' ');
			return Search<T>(GetLongest(arrayWords),x => arrayWords.All(y => DatabaseText.Contains(funcCode(x),y) || DatabaseText.Contains(funcDescription(x),y))).OrderBy(funcKey).ToList();
		}

		public static string GetLongest(IEnumerable<string> words) {
			return words.OrderByDescending(x => x.Length).FirstOrDefault()??"";
		}

		///<summary>Search is in the lists of all of them, and nowhere else in the same words: the generated filters leave it out.</summary>
		private sealed class SearchFilter<T>:ApiRowFilter<T> where T:TableBase {
			public string Search { get; set; }="";

			public override void Fill(ApiRowQuery apiRowQuery) {
				apiRowQuery.Add(nameof(Search),Search,minLength:1,maxLength:SearchLengthMax);
			}
		}
	}
}
