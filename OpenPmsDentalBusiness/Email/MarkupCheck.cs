// MARKUP-WORDS: why the text of an HTML e-mail can't be made into one, in words for whoever writes it: the line, what is wrong and the mark. Asked only after MarkupEdit has failed, so nothing is refused here that it can show.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace OpenPmsDentalBusiness {
	public static class MarkupCheck {
		///<summary>What follows a "&lt;" that begins a mark. Before anything else, as in "3 &lt; 4" or "&lt;3", it is text.</summary>
		internal const string MARK_BEGINS="[A-Za-z/!?]";
		private const string _lanThis="MarkupEdit";
		private const int LENGTH_SHOWN=50;
		private static readonly Regex _regexStart=new Regex(@"\G<(?<name>[A-Za-z][^\s<>/]*)(?<rest>(?:""[^""]*""|'[^']*'|&[<>]|(?<!&)<(?!"+MARK_BEGINS+@")|[^""'<>])*)>");
		private static readonly Regex _regexEnd=new Regex(@"\G</(?<name>[^\s<>]*)\s*>");
		private static readonly Regex _regexAttributes=new Regex(@"\A(?:\s+[A-Za-z_][\w.:-]*\s*=\s*(?:""[^""]*""|'[^']*'))*\s*\z");
		private static readonly Regex _regexStyle=new Regex(@"\G\[\[(?<name>color|font):[^:|\[\]]*\|");
		private static readonly Regex _regexImage=new Regex(@"\G\[\[img:.+?\]\]");
		///<summary>In HTML these stand alone.</summary>
		private static readonly string[] _arrayAlone={ "br","hr","img","input","meta","link","wbr" };

		///<summary>A mark that has begun and not ended yet.</summary>
		private sealed class OpenMark {
			public string Name="";
			public int Index;
			public bool IsStyle;
		}

		///<summary>The text as MarkupEdit reads it. A line ends with '\n' alone; a character that no e-mail's html can hold is a space, and the one of Shift+Enter a line's end.</summary>
		internal static string Normalize(string markup) {
			markup=markup.Replace("\r\n","\n").Replace('\r','\n').Replace('\v','\n');
			StringBuilder stringBuilder=new StringBuilder(markup.Length);
			for(int i=0;i<markup.Length;i++) {
				if(i+1<markup.Length && XmlConvert.IsXmlSurrogatePair(markup[i+1],markup[i])) {
					stringBuilder.Append(markup[i]).Append(markup[++i]);
					continue;
				}
				stringBuilder.Append(XmlConvert.IsXmlChar(markup[i]) ? markup[i] : ' ');
			}
			return stringBuilder.ToString();
		}

		///<summary>Whether what follows the text stands in a mark, between its "&lt;" and "&gt;". In a value, between quotation marks, neither of the two ends or begins one. quote: of the value that it
		///stands in, "" for none; attribute: that value's name.</summary>
		internal static bool IsInMark(string textBefore,out string attribute,out string quote) {
			attribute="";
			quote="";
			int indexMark=-1;
			int indexQuote=-1;
			for(int i=0;i<textBefore.Length;i++) {
				char c=textBefore[i];
				if(indexQuote!=-1) {
					if(c==textBefore[indexQuote]) {
						indexQuote=-1;
					}
				}
				else if(c=='&' && i+1<textBefore.Length && (textBefore[i+1]=='<' || textBefore[i+1]=='>')) {
					i++;
				}
				else if(c=='<' && (i+1==textBefore.Length || Regex.IsMatch(textBefore[i+1].ToString(),MARK_BEGINS))) {
					indexMark=i;
				}
				else if(indexMark!=-1 && c=='>') {
					indexMark=-1;
				}
				else if(indexMark!=-1 && (c=='"' || c=='\'')) {
					indexQuote=i;
				}
			}
			if(indexQuote!=-1) {
				quote=textBefore[indexQuote].ToString();
				attribute=Regex.Match(textBefore.Substring(indexMark,indexQuote-indexMark),@"([\w:-]+)\s*=\s*\z",RegexOptions.RightToLeft).Groups[1].Value;
			}
			return indexMark!=-1;
		}

		///<summary>The places of the "[[" without a "]]".</summary>
		internal static List<int> GetOpenBrackets(string text) {
			Stack<int> stackOpen=new Stack<int>();
			for(int i=0;i+1<text.Length;i++) {
				if(text[i]=='[' && text[i+1]=='[') {
					stackOpen.Push(i++);
				}
				else if(text[i]==']' && text[i+1]==']') {
					if(stackOpen.Count>0) {
						stackOpen.Pop();
					}
					i++;
				}
			}
			return stackOpen.Reverse().ToList();
		}

		///<summary>For a text that MarkupEdit could not make into an e-mail.</summary>
		internal static string GetWords(string markup) {
			string text=Normalize(markup);
			int indexBracket=GetOpenBrackets(text).DefaultIfEmpty(-1).First();
			string? words=GetWordsOfMarks(text,indexBracket,out List<(int from,int to)> listWhole);
			if(words!=null) {
				return words;
			}
			try {
				XmlDocument xmlDocument=new XmlDocument();
				using StringReader stringReader=new StringReader(MarkupEdit.ToXmlText(text));
				xmlDocument.Load(stringReader);
			}
			catch(XmlException ex) {
				string[] arrayLines=text.Split('\n');
				int line=Math.Max(1,Math.Min(arrayLines.Length,ex.LineNumber));
				return Say(line,Lans.g(_lanThis,"this can't be read as a mark of an e-mail"),arrayLines[line-1]);
			}
			foreach((int from,int to) in listWhole) {
				if(Regex.IsMatch(text.Substring(from,to-from),@"\n[*#|]|\|\||!!") || IsListLine(text,from) && text.IndexOf('\n',from,to-from)!=-1) {
					return Say(text,from,Lans.g(_lanThis,"this mark must end in the line of the list, or in the cell of the table, where it begins"));
				}
			}
			return listWhole.Count>0 ? Say(text,listWhole[0].from,Lans.g(_lanThis,"from this mark on, the marks don't fit together"))
				: Lans.g(_lanThis,"The marks of this text don't fit together.");
		}

		///<summary>The first mark that is wrong by itself or does not fit the others; null for none. listWhole: the ones that begin and end, by where they begin.</summary>
		private static string? GetWordsOfMarks(string text,int indexBracket,out List<(int from,int to)> listWhole) {
			listWhole=new List<(int from,int to)>();
			List<OpenMark> listOpen=new List<OpenMark>();
			int i=0;
			while(i<text.Length) {
				if(i==indexBracket) {
					return Say(text,i,Lans.g(_lanThis,"these brackets have no end"));
				}
				if(text[i]=='&' && i+1<text.Length && (text[i+1]=='<' || text[i+1]=='>')) {
					i+=2;
					continue;
				}
				Match match=_regexImage.Match(text,i);
				if(match.Success) {
					i+=match.Length;
					continue;
				}
				match=_regexStyle.Match(text,i);
				if(match.Success && !listOpen.Any(x => x.IsStyle && x.Name==match.Groups["name"].Value)) {
					listOpen.Add(new OpenMark { Name=match.Groups["name"].Value,Index=i,IsStyle=true });
					i+=match.Length;
					continue;
				}
				if(string.CompareOrdinal(text,i,"]]",0,2)==0) {
					int indexStyle=listOpen.FindLastIndex(x => x.IsStyle);
					if(indexStyle!=-1) {
						if(indexStyle<listOpen.Count-1) {
							return SayOpen(text,listOpen.Last(),"]]");
						}
						listWhole.Add((listOpen[indexStyle].Index,i));
						listOpen.RemoveAt(indexStyle);
					}
					i+=2;
					continue;
				}
				if(text[i]!='<' || i+1==text.Length || !Regex.IsMatch(text[i+1].ToString(),MARK_BEGINS)) {
					i++;
					continue;
				}
				if(text[i+1]=='!' || text[i+1]=='?') {
					return Say(text,i,Lans.g(_lanThis,"this can't be part of an e-mail"));
				}
				match=text[i+1]=='/' ? _regexEnd.Match(text,i) : _regexStart.Match(text,i);
				if(!match.Success) {
					return Say(text,i,Lans.g(_lanThis,"this mark isn't finished (to show a < as text, write &<)"));
				}
				string name=match.Groups["name"].Value;
				if(match.Value.Contains('\n') && !listOpen.Any(x => IsPartOfItsOwn(x.Name))) {
					return Say(text,i,Lans.g(_lanThis,"a mark must stand on one line"));
				}
				if(text[i+1]=='/') {
					if(listOpen.Count>0 && listOpen.Last().Name==name && !listOpen.Last().IsStyle) {
						listWhole.Add((listOpen.Last().Index,i));
						listOpen.RemoveAt(listOpen.Count-1);
						i+=match.Length;
						continue;
					}
					if(listOpen.Any(x => !x.IsStyle && x.Name==name)) {
						return SayOpen(text,listOpen.Last(),match.Value);
					}
					if(listOpen.Count>0 && string.Equals(listOpen.Last().Name,name,StringComparison.OrdinalIgnoreCase)) {
						return Say(text,listOpen.Last().Index,Lans.g(_lanThis,"this mark and its end must be written alike, with")+" "+match.Value);
					}
					return Say(text,i,Lans.g(_lanThis,"this mark ends nothing"));
				}
				string rest=match.Groups["rest"].Value;
				bool isWhole=rest.EndsWith("/",StringComparison.Ordinal);
				if(isWhole) {
					rest=rest.Substring(0,rest.Length-1);
				}
				if(!_regexAttributes.IsMatch(rest)) {
					return Say(text,i,Lans.g(_lanThis,"what stands in this mark must be written as name=\"value\""));
				}
				if(!isWhole) {
					listOpen.Add(new OpenMark { Name=name,Index=i });
				}
				else if(listOpen.Count==0 && !IsListLine(text,i) && !IsInTable(text,i)) {
					return SayAlone(text,i,name);
				}
				i+=match.Length;
			}
			//Of several, the innermost is the one that was forgotten.
			return listOpen.Count==0 ? null : SayOpen(text,listOpen.Last(),"");
		}

		///<summary>MarkupEdit takes these as they are, with what is in them.</summary>
		private static bool IsPartOfItsOwn(string name) {
			return Array.IndexOf(new[] { "h1","h2","h3","ol","ul","table" },name)!=-1;
		}

		private static bool IsListLine(string text,int index) {
			int indexLine=index==0 ? 0 : text.LastIndexOf('\n',index-1)+1;
			return text[indexLine]=='*' || text[indexLine]=='#';
		}

		private static bool IsInTable(string text,int index) {
			int indexTable=text.LastIndexOf("{|\n",index,StringComparison.Ordinal);
			return indexTable!=-1 && text.IndexOf("\n|}",indexTable,StringComparison.Ordinal)>index;
		}

		///<summary>A mark that should have ended before textNext, or at all when that is "".</summary>
		private static string SayOpen(string text,OpenMark openMark,string textNext) {
			if(!openMark.IsStyle && Array.IndexOf(_arrayAlone,openMark.Name.ToLowerInvariant())!=-1) {
				return SayAlone(text,openMark.Index,openMark.Name);
			}
			return Say(text,openMark.Index,textNext=="" ? Lans.g(_lanThis,"this mark has no end") : Lans.g(_lanThis,"this mark must end before")+" "+textNext);
		}

		private static string SayAlone(string text,int index,string name) {
			if(name.ToLowerInvariant()=="br") {
				return Say(text,index,Lans.g(_lanThis,"for a new line, press Enter instead of this mark"));
			}
			return Say(text,index,Lans.g(_lanThis,"this mark needs an end of its own,")+" </"+name+">");
		}

		///<summary>With the mark that begins at index: to its own end, or for brackets and unfinished ones to the end of the line.</summary>
		private static string Say(string text,int index,string words) {
			Match match=Regex.Match(text.Substring(index),text[index]=='<' ? @"\A<(?:!--.*?-->|[^<>]*>?)" : @"\A[^\n]*",RegexOptions.Singleline);
			return Say(text.Take(index).Count(x => x=='\n')+1,words,match.Value);
		}

		private static string Say(int line,string words,string mark) {
			mark=Regex.Replace(mark,@"\s+"," ").Trim();
			if(mark.Length>LENGTH_SHOWN) {
				mark=mark.Substring(0,LENGTH_SHOWN)+"...";
			}
			return Lans.g(_lanThis,"Line")+" "+line+": "+words+": "+mark;
		}
	}
}
