// PII-MASK (docs/specs/private-fields-on-screens.md, section 2a): a page as a window shows it, such as a clearinghouse's benefits page. What is stored and what is printed is the page itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness {
	public static partial class MessageTextShown {
		private const string ATTRIBUTES=@"(?>(?:=\s*""[^""]*""|=\s*'[^']*'|[^>])*)";
		///<summary>What is no text of the page, whole, as a browser with scripts off reads it: a comment, a script, a style sheet, a declaration; then a tag, whose attributes may hold a >. What this misses counts as text and is masked rather than left out; so does all that follows a
		///tag without an end.</summary>
		private static readonly Regex _regexHtmlMarkup=new Regex(@"<!--(?:-?>|.*?(?:--!?>|\z))|<(?<raw>script|style)(?=[\s/>])"+ATTRIBUTES+@">.*?(?:</\k<raw>(?=[\s/>])[^>]*>|\z)|<[!?][^>]*>|<(?<close>/?)(?<tag>[A-Za-z][^\s/>]*)(?<attributes>"+ATTRIBUTES+")>|(?<endless><)(?:/?[A-Za-z]|[!?])",
			RegexOptions.IgnoreCase|RegexOptions.Singleline);
		private static readonly Regex _regexHtmlEntity=new Regex(@"\G&(?:#[0-9]{1,7}|#[xX][0-9A-Fa-f]{1,6}|[A-Za-z][A-Za-z0-9]{1,31});?");
		private static readonly Regex _regexColspan=new Regex(@"\bcolspan\s*=\s*[""']?\s*(?<count>\d{1,2})",RegexOptions.IgnoreCase);
		private static readonly Regex _regexHtmlAttribute=new Regex(@"(?<name>[^\s=/>]+)(?:\s*=\s*(?:""(?<value>[^""]*)""|'(?<value>[^']*)'|(?<value>[^\s>]+)))?");
		///<summary>Attributes that a browser shows, beside the value of a button and of an input that is not hidden.</summary>
		private static readonly HashSet<string> _hashSetAttributesShown=new HashSet<string>(new[] { "alt","label","placeholder","title" },StringComparer.OrdinalIgnoreCase);
		///<summary>Tags within a line: what stands before and after them is one text. Every other tag ends it.</summary>
		private static readonly HashSet<string> _hashSetTagsInline=new HashSet<string>(new[] { "a","abbr","acronym","b","bdi","bdo","big","cite","code","data","del","dfn","em","font","i","img","input","ins","kbd","label","mark","nobr","o:p","q","s","samp","small","span",
			"strike","strong","sub","sup","time","tt","u","var","wbr" },StringComparer.OrdinalIgnoreCase);

		///<summary>The page for this user, with the transaction that names the patient and the subscribers; as GetShownAsync.</summary>
		public static Task<string> GetPageShownAsync(string? html,Etrans? etrans) {
			return RunMask(html,etrans,GetPageShown);
		}

		///<summary>Masks what the page shows: its text, and the text of the attributes that a browser shows (the value of an input or a button, title, alt, placeholder, label); never a tag, another attribute, a style or a script. A value is found also with tags or entities within it (000-45-&lt;b&gt;1234&lt;/b&gt;), and in a table beside its word or below it.</summary>
		public static string GetPageShown(string? html,bool isBirthdateHidden,bool isSsnHidden,List<Patient>? listPatients=null) {
			if(string.IsNullOrWhiteSpace(html) || (!isBirthdateHidden && !isSsnHidden)) {
				return html??"";
			}
			string page=html!;
			bool[] arrayIsMasked=new bool[page.Length];//where a character of the page's text begins that is to be an x
			PageText pageText=new PageText(page);
			HashSet<string> hashSetNumbers=new HashSet<string>(StringComparer.Ordinal);
			string masked=MaskBelowHeadings(pageText,isBirthdateHidden,isSsnHidden,hashSetNumbers);
			masked=MaskByPattern(masked,isBirthdateHidden,isSsnHidden,isInColumns:false);
			masked=MaskOwn(ReplaceNumbers(masked,hashSetNumbers),isBirthdateHidden,isSsnHidden,listPatients);
			if(masked.Length!=pageText.Text.Length) {
				throw new InvalidOperationException("A mask is as long as what it masks.");
			}
			for(int i=0;i<masked.Length;i++) {
				if(masked[i]!=pageText.Text[i] && pageText.ListStarts[i]>=0) {
					arrayIsMasked[pageText.ListStarts[i]]=true;
				}
			}
			StringBuilder stringBuilder=new StringBuilder(page.Length);
			for(int i=0;i<page.Length;i++) {
				if(!arrayIsMasked[i]) {
					stringBuilder.Append(page[i]);
					continue;
				}
				stringBuilder.Append('x');
				i+=GetCharLength(page,i)-1;
			}
			return stringBuilder.ToString();
		}

		///<summary>1, or the length of the entity that begins here.</summary>
		private static int GetCharLength(string page,int idx) {
			return TryDecodeEntity(page,idx,out string _,out int length) ? length : 1;
		}

		private static bool TryDecodeEntity(string page,int idx,out string text,out int length) {
			text="";
			length=0;
			if(page[idx]!='&') {
				return false;
			}
			Match match=_regexHtmlEntity.Match(page,idx);
			if(!match.Success) {
				return false;
			}
			string entity=match.Value.EndsWith(";",StringComparison.Ordinal) ? match.Value : match.Value+";";//A browser takes &#160 and &nbsp without it.
			text=WebUtility.HtmlDecode(entity);
			length=match.Length;
			return text!=entity;
		}

		///<summary>What stands below the word: in the same column of its table, or outside a table in the next line. Text of a pre element as in a report.</summary>
		private static string MaskBelowHeadings(PageText pageText,bool isBirthdateHidden,bool isSsnHidden,HashSet<string> hashSetNumbers) {
			string text=pageText.Text;
			string MaskNumberFound(string number) {
				hashSetNumbers.Add(Strip(number));
				return MaskDigitsButFour(number);
			}
			void MaskBlock(PageBlock pageBlock,Func<string,string> funcMask) {
				text=text.Substring(0,pageBlock.Start)+funcMask(text.Substring(pageBlock.Start,pageBlock.Length))+text.Substring(pageBlock.Start+pageBlock.Length);
			}
			void MaskKind(Regex regexWord,Regex regexValue,Func<string,string> funcMask) {
				foreach(PageBlock pageBlock in pageText.ListBlocks.Where(x => x.IsPre)) {
					MaskBlock(pageBlock,x => MaskColumn(x,regexWord,regexValue,funcMask));
				}
				bool IsHeading(PageBlock pageBlock) => regexWord.IsMatch(pageText.Text.Substring(pageBlock.Start,pageBlock.Length));
				bool HasDigit(PageBlock pageBlock) => pageText.Text.Substring(pageBlock.Start,pageBlock.Length).Any(char.IsDigit);
				PageBlock? pageBlockBefore=null;
				foreach(PageBlock pageBlock in pageText.ListBlocks.Where(x => !x.IsPre && x.Table==0)) {
					if(pageBlockBefore!=null && !HasDigit(pageBlockBefore) && IsHeading(pageBlockBefore)) {
						MaskBlock(pageBlock,x => regexValue.Replace(x,y => ReplaceValue(y,funcMask)));
					}
					pageBlockBefore=pageBlock;
				}
				foreach(IGrouping<int,PageBlock> table in pageText.ListBlocks.Where(x => !x.IsPre && x.Table!=0).GroupBy(x => x.Table)) {
					List<PageBlock> listHeadings=new List<PageBlock>();
					foreach(List<PageBlock> listRow in table.GroupBy(x => x.Row).Select(x => x.ToList())) {
						if(!listRow.Exists(HasDigit)) {
							List<PageBlock> listFound=listRow.FindAll(IsHeading);
							if(listFound.Count>0) {
								listHeadings=listFound;
							}
							continue;
						}
						foreach(PageBlock pageBlock in listRow.Where(x => listHeadings.Exists(y => x.Column<y.Column+y.CountColumns && y.Column<x.Column+x.CountColumns))) {
							MaskBlock(pageBlock,x => regexValue.Replace(x,y => ReplaceValue(y,funcMask)));
						}
					}
				}
			}
			if(isBirthdateHidden) {
				MaskKind(_regexWordBirth,_regexDate,MaskDate);
			}
			if(isSsnHidden) {
				MaskKind(_regexWordSsn,_regexNineDigits,MaskNumberFound);
			}
			return text;
		}

		///<summary>A piece of the page's text that no tag breaks but those within a line.</summary>
		private class PageBlock {
			public int Start;
			public int Length;
			///<summary>0: in no table.</summary>
			public int Table;
			public int Row;
			public int Column;
			public int CountColumns=1;
			public bool IsPre;
		}

		///<summary>The text as it is read on the page, with the place of each character in the page.</summary>
		private class PageText {
			private readonly StringBuilder _stringBuilder=new StringBuilder();
			///<summary>Where the text stands now: the tables that are open, the innermost last.</summary>
			private readonly List<PageBlock> _listOpen=new List<PageBlock> { new PageBlock() };
			private readonly List<(int start,int end)> _listAttributes=new List<(int start,int end)>();
			///<summary>The next character is the first in a box, or after it: apart from a digit or a letter beside the box.</summary>
			private bool _isBoxEdge;
			private int _countTables;
			private int _countPre;
			private int _idxBlock;
			public string Text { get; }
			///<summary>For each character of Text: where it stands in the page. -1: in no place, such as the break between two blocks.</summary>
			public List<int> ListStarts { get; }=new List<int>();
			public List<PageBlock> ListBlocks { get; }=new List<PageBlock>();

			public PageText(string page) {
				int idx=0;
				for(Match match=_regexHtmlMarkup.Match(page);match.Success && match.Groups["endless"].Length==0;match=match.NextMatch()) {
					AddText(page,idx,match.Index);
					idx=match.Index+match.Length;
					string tag=match.Groups["tag"].Value.ToLowerInvariant();
					if(match.Groups["close"].Length==0) {
						AddAttributes(page,tag,match.Groups["attributes"]);
					}
					if(tag!="" && !_hashSetTagsInline.Contains(tag)) {//a comment or a script stands within a text too
						AddTag(tag,match.Groups["close"].Length>0,match.Groups["attributes"].Value);
					}
				}
				AddText(page,idx,page.Length);
				EndBlock('\n');
				_countPre=0;
				foreach((int start,int end) in _listAttributes) {//after the page's text, each on a line of its own: they stand in no column and below no word
					AddText(page,start,end);
					Add('\n',-1);
					_idxBlock=_stringBuilder.Length;
				}
				Text=_stringBuilder.ToString();
			}

			///<summary>The value of an input stands in the page's text, beside its word; the others appear by themselves.</summary>
			private void AddAttributes(string page,string tag,Group groupAttributes) {
				List<Match> listMatches=_regexHtmlAttribute.Matches(groupAttributes.Value).Cast<Match>().ToList();
				bool IsNamed(Match match,string name) => string.Equals(match.Groups["name"].Value,name,StringComparison.OrdinalIgnoreCase);
				bool isHidden=tag=="input" && listMatches.Exists(x => IsNamed(x,"type") && string.Equals(x.Groups["value"].Value.Trim(),"hidden",StringComparison.OrdinalIgnoreCase));
				foreach(Match match in listMatches.Where(x => x.Groups["value"].Length>0)) {
					int start=groupAttributes.Index+match.Groups["value"].Index;
					int end=start+match.Groups["value"].Length;
					if(tag=="input" && IsNamed(match,"value") && !isHidden) {
						_isBoxEdge=true;
						AddText(page,start,end);
						_isBoxEdge=true;
					}
					else if(_hashSetAttributesShown.Contains(match.Groups["name"].Value) || (tag=="button" && IsNamed(match,"value"))) {
						_listAttributes.Add((start,end));
					}
				}
			}

			private void AddTag(string tag,bool isClose,string attributes) {
				PageBlock pageBlockOpen=_listOpen[_listOpen.Count-1];
				bool isCell=tag=="td" || tag=="th";
				EndBlock(isCell ? '\t' : '\n');//the cells of a row are one line, and their numbers never one number
				if(tag=="pre") {
					_countPre=isClose ? 0 : 1;
				}
				else if(tag=="table" && !isClose) {
					_listOpen.Add(new PageBlock { Table=++_countTables,Column=-1 });
				}
				else if(tag=="table" && _listOpen.Count>1) {
					_listOpen.RemoveAt(_listOpen.Count-1);
				}
				else if(tag=="tr" && !isClose) {
					pageBlockOpen.Row++;
					pageBlockOpen.Column=-1;
					pageBlockOpen.CountColumns=1;
				}
				else if(isCell && !isClose) {
					Match match=_regexColspan.Match(attributes);
					pageBlockOpen.Column+=pageBlockOpen.Column<0 ? 1 : pageBlockOpen.CountColumns;
					pageBlockOpen.CountColumns=match.Success ? Math.Max(1,int.Parse(match.Groups["count"].Value,CultureInfo.InvariantCulture)) : 1;
				}
			}

			private void EndBlock(char separator) {
				if(_stringBuilder.Length==_idxBlock) {
					if(separator=='\n' && _idxBlock>0 && ListStarts[_idxBlock-1]==-1) {
						_stringBuilder[_idxBlock-1]='\n';//the end of the row after the end of its last cell
					}
					return;
				}
				PageBlock pageBlockOpen=_listOpen[_listOpen.Count-1];
				ListBlocks.Add(new PageBlock { Start=_idxBlock,Length=_stringBuilder.Length-_idxBlock,Table=pageBlockOpen.Table,Row=pageBlockOpen.Row,Column=pageBlockOpen.Column,CountColumns=pageBlockOpen.CountColumns,IsPre=_countPre>0 });
				Add(separator,-1);
				_idxBlock=_stringBuilder.Length;
			}

			private void Add(char character,int start) {
				if(_isBoxEdge && start>=0 && char.IsLetterOrDigit(character) && _stringBuilder.Length>_idxBlock && char.IsLetterOrDigit(_stringBuilder[_stringBuilder.Length-1])) {
					_stringBuilder.Append(' ');
					ListStarts.Add(-1);
				}
				_isBoxEdge=false;
				_stringBuilder.Append(character);
				ListStarts.Add(start);
			}

			private void AddText(string page,int idxFrom,int idxTo) {
				for(int i=idxFrom;i<idxTo;i++) {
					int start=i;
					string text=page[i].ToString();
					if(TryDecodeEntity(page,i,out string decoded,out int length) && i+length<=idxTo) {
						text=decoded;
						i+=length-1;
					}
					foreach(char character in text) {
						AddChar(character,start);
					}
				}
			}

			private void AddChar(char character,int start) {
				if(character=='\u00ad' || character=='\ufeff' || (character>='\u200b' && character<='\u200d') || character=='\u2060') {
					return;//nobody sees it
				}
				if(char.IsWhiteSpace(character)) {
					if(_countPre>0) {
						Add(character=='\r' || character=='\n' ? character : ' ',start);
					}
					else if(_stringBuilder.Length>_idxBlock && _stringBuilder[_stringBuilder.Length-1]!=' ') {//several are one space, and none begins a block
						Add(' ',start);
					}
					return;
				}
				if((character>='\u2010' && character<='\u2015') || character=='\u2212') {
					character='-';
				}
				Add(character,start);
			}
		}
	}
}
