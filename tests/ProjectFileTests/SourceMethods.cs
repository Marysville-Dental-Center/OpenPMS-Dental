// READS-G8 (docs/specs/api-reads.md, sections 5.3 and 15.1): the methods of the program's source and who calls whom, read as text, for the lists of reads. The rules are those of
// tools/read_inventory.py, which makes the inventory of the design.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ProjectFileTests {
	///<summary>One method of the source. It knows no types: a method is its class and name, so overloads are one, and a call through an object or a delegate is not seen.</summary>
	internal class SourceMethod {
		public string Class;
		public string Name;
		///<summary>Of a window, a control or a class beside them.</summary>
		public bool IsUi;
		///<summary>In the class of a list that is kept in memory.</summary>
		public bool IsCache;
		///<summary>The method's text; comments and what stands in quotes are blanks.</summary>
		public string Text;
		public string FullName => Class+"."+Name;
	}

	internal static class SourceMethods {
		///<summary>#region and the like. Their words are no code: from "#region Rules (no database)" the method below would be called Rules, and "#endregion classes" would hide one.</summary>
		private static readonly Regex _regexDirective=new Regex(@"^[ \t]*#[^\n]*",RegexOptions.Compiled|RegexOptions.Multiline);
		private static readonly Regex _regexToken=new Regex("//[^\\n]*|/\\*.*?\\*/|\"\"\"+.*?\"\"\"+|(?<hole>\\$@\"|@\\$\"|\\$\")|@\"(?:[^\"]|\"\")*\"|\"(?:\\\\.|[^\"\\\\\\n])*\"|'(?:\\\\.|[^'\\\\\\n])[^'\\n]{0,8}'|[{};]",
			RegexOptions.Compiled|RegexOptions.Singleline);
		private static readonly Regex _regexType=new Regex(@"\b(class|struct|interface|enum|record)\s+(\w+)",RegexOptions.Compiled);
		private static readonly Regex _regexCall=new Regex(@"\b([A-Z]\w*)\s*\.\s*([A-Z]\w*)\s*(?:<[\w<>\[\], .?]*>)?\(",RegexOptions.Compiled);
		private static readonly Regex _regexCallOwn=new Regex(@"(?<![\w.])([A-Z]\w*)\s*(?:<[\w<>\[\], .?]*>)?\(",RegexOptions.Compiled);
		private static readonly Regex _regexRead=new Regex(@"\b(?:Db|DataCore)\.(?:GetTable|GetTableLow|GetTableOld|GetList|GetListLong|GetListString|GetScalar|GetLong|GetInt|GetCount)\s*(?:<[^;(]*>)?\("
			+@"|\b\w+Crud\.(?:SelectOne|SelectMany\w*)\s*\(|\b(?:Reports|ReportsComplex)\.GetTable\s*\(|\bApiRows\.(?:Get|GetMany|List)\s*(?:<[^;(]*>)?\("
			+@"|\b(?:dcon|dconn|dcOD|con|dataConnection|dataConn|_dataConnection)\.(?:GetTable|GetScalar|GetList|GetCount)\s*\(|\bExecute(?:Reader|Scalar)\s*\(",RegexOptions.Compiled);
		private static readonly Regex _regexWrite=new Regex(@"\bDb\.NonQ\w*\s*\(|\b\w+Crud\.(?:Insert|Update|Delete|Sync|Upsert|ClearFkey)\w*\s*\(|\bDataCore\.NonQ\w*\s*\(",RegexOptions.Compiled);
		///<summary>Not on the window's thread: what stands in the brackets of these.</summary>
		private static readonly Regex _regexBackground=new Regex(@"\bTask\s*\.\s*Run\s*(?:<[^;(]*>)?\(|\bnew\s+(?:ODThread|Thread)\s*\(|\bThreadPool\s*\.\s*QueueUserWorkItem\s*\(",RegexOptions.Compiled);
		private static readonly Regex _regexLooksRead=new Regex(@"^(Get|Refresh|List|Select|Is|Has|Count|Load|Find|Search|Are|Does)[A-Z]?",RegexOptions.Compiled);
		///<summary>What they write beside a question (the audit trail, signals, a computer's settings) makes no save of it.</summary>
		private static readonly HashSet<string> _hashSetLogs=new HashSet<string> { "SecurityLogs","Signalods","SecurityLogHashes","EntryLogs","Computers","ComputerPrefs","ActiveInstances","Prefs",
			"UserOdPrefs","DeletedObjects" };

		///<summary>For each class of the windows, the reading methods it calls and waits for, and its own SQL: every read that is on the window's thread. Lists in memory are not counted, nor
		///what a save reads on its way.</summary>
		public static SortedDictionary<string,SortedSet<string>> FindReadsThatWait(List<SourceMethod> listMethods) {
			ILookup<string,SourceMethod> lookupMethods=listMethods.ToLookup(x => x.FullName,StringComparer.Ordinal);
			Dictionary<string,List<SourceMethod>> dictCallers=new Dictionary<string,List<SourceMethod>>(StringComparer.Ordinal);
			foreach(SourceMethod sourceMethod in listMethods) {
				foreach(string name in GetCalls(sourceMethod.Text,sourceMethod).Where(x => lookupMethods.Contains(x)).Distinct()) {
					if(!dictCallers.TryGetValue(name,out List<SourceMethod> listCallers)) {
						listCallers=new List<SourceMethod>();
						dictCallers.Add(name,listCallers);
					}
					listCallers.Add(sourceMethod);
				}
			}
			//Below the windows: what writes or calls such a method is a save, but a reader that brings something up to date on its way still answers a window.
			HashSet<SourceMethod> hashSetSaving=Spread(listMethods.Where(x => !x.IsUi && !_hashSetLogs.Contains(x.Class) && _regexWrite.IsMatch(x.Text)),dictCallers,x => !_hashSetLogs.Contains(x.Class));
			hashSetSaving.RemoveWhere(x => !_regexWrite.IsMatch(x.Text) && _regexLooksRead.IsMatch(x.Name));
			HashSet<SourceMethod> hashSetReading=Spread(listMethods.Where(x => !x.IsUi && !x.IsCache && !hashSetSaving.Contains(x) && _regexRead.IsMatch(x.Text)),dictCallers,
				x => !x.IsCache && !hashSetSaving.Contains(x));
			HashSet<string> hashSetNames=new HashSet<string>(hashSetReading.Select(x => x.FullName),StringComparer.Ordinal);
			SortedDictionary<string,SortedSet<string>> dictWindows=new SortedDictionary<string,SortedSet<string>>(StringComparer.Ordinal);
			foreach(SourceMethod sourceMethod in listMethods.Where(x => x.IsUi)) {
				string text=BlankBackground(sourceMethod.Text);
				List<string> listReads=GetCalls(text,null).Where(x => hashSetNames.Contains(x)).ToList();
				if(_regexRead.IsMatch(text)) {
					listReads.Add("SQL in "+sourceMethod.Name);
				}
				if(listReads.Count==0) {
					continue;
				}
				if(!dictWindows.TryGetValue(sourceMethod.Class,out SortedSet<string> setReads)) {
					setReads=new SortedSet<string>(StringComparer.Ordinal);
					dictWindows.Add(sourceMethod.Class,setReads);
				}
				setReads.UnionWith(listReads);
			}
			return dictWindows;
		}

		///<summary>These methods and everything below the windows that calls one of them.</summary>
		private static HashSet<SourceMethod> Spread(IEnumerable<SourceMethod> enumerableStart,Dictionary<string,List<SourceMethod>> dictCallers,Func<SourceMethod,bool> funcIsTaken) {
			HashSet<SourceMethod> hashSet=new HashSet<SourceMethod>(enumerableStart);
			Stack<SourceMethod> stack=new Stack<SourceMethod>(hashSet);
			while(stack.Count>0) {
				if(!dictCallers.TryGetValue(stack.Pop().FullName,out List<SourceMethod> listCallers)) {
					continue;
				}
				foreach(SourceMethod sourceMethod in listCallers.Where(x => !x.IsUi && funcIsTaken(x))) {
					if(hashSet.Add(sourceMethod)) {
						stack.Push(sourceMethod);
					}
				}
			}
			return hashSet;
		}

		///<summary>The methods called by name: Class.Method, and of sourceMethod's own class.</summary>
		private static IEnumerable<string> GetCalls(string text,SourceMethod sourceMethod) {
			foreach(Match match in _regexCall.Matches(text)) {
				yield return match.Groups[1].Value+"."+match.Groups[2].Value;
			}
			if(sourceMethod==null) {
				yield break;
			}
			foreach(Match match in _regexCallOwn.Matches(text)) {
				if(match.Groups[1].Value!=sourceMethod.Name) {
					yield return sourceMethod.Class+"."+match.Groups[1].Value;
				}
			}
		}

		private static string BlankBackground(string text) {
			StringBuilder stringBuilder=null;
			foreach(Match match in _regexBackground.Matches(text)) {
				stringBuilder=stringBuilder??new StringBuilder(text);
				int depth=1;
				for(int i=match.Index+match.Length;i<text.Length && depth>0;i++) {
					depth+=text[i]=='(' ? 1 : text[i]==')' ? -1 : 0;
					stringBuilder[i]=' ';
				}
			}
			return stringBuilder?.ToString()??text;
		}

		///<summary>The methods, constructors and properties of a file.</summary>
		public static List<SourceMethod> Read(string text,bool isUi) {
			List<SourceMethod> listMethods=new List<SourceMethod>();
			StringBuilder stringBuilder=new StringBuilder(text.Length);//the text so far, blanked: each character keeps its place
			Stack<Block> stack=new Stack<Block>();
			int position=0;
			int startOfHeader=0;
			while(true) {
				Match match=_regexToken.Match(text,position);
				if(!match.Success) {
					break;
				}
				int end=match.Index+match.Length;
				stringBuilder.Append(text,position,match.Index-position);
				char first=text[match.Index];
				if(match.Groups["hole"].Success) {
					end=FindEndOfInterpolated(text,end,match.Value.Contains("@"));
				}
				position=end;
				if("{};".IndexOf(first)<0) {
					bool isText="\"$@".IndexOf(first)>=0;
					for(int i=match.Index;i<end;i++) {
						stringBuilder.Append(text[i]=='\n' ? '\n' : isText && (i==match.Index || i==end-1) ? '"' : ' ');
					}
					continue;
				}
				string header=_regexDirective.Replace(stringBuilder.ToString(startOfHeader,match.Index-startOfHeader),"");//here, and not in the whole text: "#endregion*/" ends a comment
				stringBuilder.Append(first);
				Block blockAround=stack.Count>0 ? stack.Peek() : null;
				if(first=='{') {
					Block block=new Block { Start=startOfHeader,IsCache=blockAround!=null && blockAround.IsCache };
					Match matchType=_regexType.Match(header);
					if(Regex.IsMatch(header,@"\bnamespace\b")) {
						//no type and no method
					}
					else if(matchType.Success && (blockAround==null || blockAround.Type!=null || !blockAround.IsInMethod)) {
						block.Type=matchType.Groups[2].Value;
						block.IsCache=Regex.IsMatch(header,@"Cache\w*Abs\s*<") || (block.Type.EndsWith("Cache",StringComparison.Ordinal) && header.Contains("Cache"));
					}
					else if(blockAround?.Type!=null) {
						block.Method=GetMember(header);
						block.IsInMethod=true;
					}
					else {
						block.IsInMethod=blockAround!=null && blockAround.IsInMethod;
					}
					stack.Push(block);
				}
				else if(first=='}') {
					if(stack.Count>0) {
						Block block=stack.Pop();
						if(!string.IsNullOrEmpty(block.Method)) {
							Add(block.Method,block.Start,block.IsCache);
						}
					}
				}
				else if(blockAround?.Type!=null && header.Contains("=>")) {
					string name=GetMember(header.Substring(0,header.IndexOf("=>",StringComparison.Ordinal)));
					if(name!="") {
						Add(name,startOfHeader,blockAround.IsCache);
					}
				}
				startOfHeader=end;
			}
			return listMethods;
			void Add(string name,int start,bool isCache) {
				listMethods.Add(new SourceMethod { Class=stack.First(x => x.Type!=null).Type,Name=name,IsUi=isUi,IsCache=isCache,Text=stringBuilder.ToString(start,stringBuilder.Length-start) });
			}
		}

		private class Block {
			public string Type;
			public string Method;
			public bool IsInMethod;
			public bool IsCache;
			public int Start;
		}

		///<summary>The end of an interpolated text that begins at i: its holes hold code, with texts of their own.</summary>
		private static int FindEndOfInterpolated(string text,int i,bool isVerbatim) {
			int depth=0;
			while(i<text.Length) {
				char c=text[i];
				char next=i+1<text.Length ? text[i+1] : '\0';
				if(depth==0) {
					if(c=='"') {
						if(!isVerbatim || next!='"') {
							return i+1;
						}
						i++;
					}
					else if(c=='\\' && !isVerbatim) {
						i++;
					}
					else if(c=='{') {
						if(next=='{') {
							i++;
						}
						else {
							depth=1;
						}
					}
				}
				else if("\"'$@".IndexOf(c)>=0) {
					Match match=_regexToken.Match(text,i);
					if(match.Success && match.Index==i) {
						i=match.Groups["hole"].Success ? FindEndOfInterpolated(text,i+match.Length,match.Value.Contains("@")) : i+match.Length;
						continue;
					}
				}
				else if(c=='{') {
					depth++;
				}
				else if(c=='}') {
					depth--;
				}
				i++;
			}
			return text.Length;
		}

		///<summary>The name of the member that a header declares; "" for a field with a value.</summary>
		private static string GetMember(string header) {
			header=Regex.Replace(header,@"^\s*(?:\[[^\]]*\]\s*)+","");
			header=Regex.Replace(header,@"^(\s*(?:(?:public|private|protected|internal|static|virtual|override|sealed|new|async|unsafe)\s+)*)\((?:[^()]|\([^()]*\))*\)\??\s+(?=\w)","$1");//a tuple as the answer is no name
			if(Regex.IsMatch(header.Split('(')[0],@"[^=!<>]=[^=>]")) {
				return "";
			}
			Match match=Regex.Match(header,@"([\w.]+)\s*(?:<[\w, ]+>)?\s*\(");
			if(match.Success) {
				return match.Groups[1].Value.Split('.').Last();
			}
			return Regex.Match(header.Trim(),@"(\w+)$").Groups[1].Value;
		}
	}
}
