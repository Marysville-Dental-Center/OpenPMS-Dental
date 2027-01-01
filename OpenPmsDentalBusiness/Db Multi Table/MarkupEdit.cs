using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using CodeBase;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness {
	public class MarkupEdit {
		///<summary>The text of HTML e-mails</summary>
		private static string _lanThis="MarkupEdit";
		private const string _odWikiImage=@"\[\[(img:).+?\]\]";
		private const string _odWikiColor=@"\[\[(color:).*?\]\]";
		private const string _odWikiFont=@"\[\[(font:).*?\]\]";
		private const string _odWikiTable=@"\{\|\n.+?\n\|\}";
		private const string _htmlTag="(?<!&)<.+?(?<!&)>";
		private const string MARK_NBSP="{{nbsp}}";
		private const char ZERO_WIDTH_SPACE='\u200B';

		///<summary>Returns all of the names of the images in the markup.</summary>
		public static List<string> GetImageNames(string markup) {		
			//[[img:myimage.jpg]]------------------------------------------------------------------------------------------------------------
			MatchCollection matches=Regex.Matches(markup,_odWikiImage);
			List<string> retVal=new List<string>();
			foreach(Match match in matches) {
				retVal.Add(match.Value.Substring(match.Value.IndexOf(":") + 1).TrimEnd("]".ToCharArray()));
			}
			return retVal;
		}

		///<summary>Converts an image markup tag like [[img:myimage.jpeg]] to html.</summary>
		private static string TranslateEmailImages(string s) {
			List<string> listImageNames=GetImageNames(s);
			MarkupPictures.Load(s);
			foreach(string imgName in listImageNames) {
				string fullPath;
				if(MiscUtils.IsValidHttpUri(imgName)) {
					fullPath=imgName;
				}
				else if(MarkupPictures.TryFindForEmail(imgName,out string nameFound,out byte[] arrayPicture)) {
					fullPath=nameFound==null ? imgName : EmailPictures.MakeTempCopyOf(nameFound,arrayPicture);//as for cloud storage below
				}
				else {
					//Not a url. An A-Z image.
					fullPath=StoredFiles.TryGetMarkupImagePath(imgName)??"";//no picture for a name that is not used
					if(fullPath!="") {
						fullPath=EmailPictures.TryGetExistingPath(imgName)??fullPath;//the one that is sent
					}
					if(CloudStorage.IsCloudStorage && fullPath!="") {				
						//Sending the email attaches its images from local files (this html, EmailPictures.ReplaceSources), so we download the images
						//to temp files; the preview loads them from there too (GetImageFolders).
						fullPath=EmailPictures.MakeTempCopy(fullPath,CloudStorage.Download(Path.GetDirectoryName(fullPath),Path.GetFileName(fullPath)));
					}
				}
				s=s.Replace($"[[img:{imgName}]]","<img src=\""+fullPath+"\"></img>");//"\" />");
			}
			return s;
		}

		///<summary>The local folders the images of TranslateToXhtml's html come from, for the browser that shows it (ODWebView2.NavigateToHtml loads
		///files from no other folder): the A to Z folder's EmailImages folder, when the A to Z folder is a local or network folder, and the program's temp
		///folder, which holds the images downloaded from cloud storage (as files, because sending the email attaches them from there, see
		///EmailPictures.ReplaceSources). Never throws: a folder that cannot be found is left out.</summary>
		public static List<string> GetImageFolders() {
			Meth.NoCheckMiddleTierRole();
			List<string> listFolders=new List<string>();
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ && !Api.ImagesArea.PracticeFiles.IsServed(Api.ImagesArea.PracticeFolder.EmailImages)) {
				try {
					listFolders.Add(ImageStore.GetEmailImagePath());
				}
				catch(Exception ex) {
					ex.DoNothing();
				}
			}
			try {
				listFolders.Add(PrefC.GetTempFolderPath());
			}
			catch(Exception ex) {
				ex.DoNothing();
			}
			return listFolders;
		}

		public static Regex GetHtmlTagRegex() {
			return new Regex(@"<\s*([^ >]+)[^>]*>.*?<\s*/\s*\1\s*>");
		}

		///<summary>Determines if the given text contains any HTML tags, ex <a href="opendental.com">opendental.com</a> or any markup tags that
		///would result in HTML tags being added to the text when run through MarkupEdit.TranslateToXhtml()</summary>
		public static bool ContainsOdHtmlTags(string text) {
			return GetHtmlTagRegex().IsMatch(text??"")||ContainsOdMarkupForEmail(text??"");
		}

		///<summary>Determines if the given text contains any OD Markup tags that would be replaced with HTML tags in an email.</summary>
		public static bool ContainsOdMarkupForEmail(string text) {
			List<string> listOdWikiRegex=new List<string> {
				_odWikiImage,
				_odWikiColor,
				_odWikiFont,
				_odWikiTable,
			};
			//[[odmarkup]] or OD ordered/unorderd lists
			return listOdWikiRegex.Select(x => Regex.Matches(text,x,RegexOptions.Singleline)).Any(x => x.Count>0)
				|| ProcessList(text,"#")!=text || ProcessList(text,"*")!=text;
		}

		///<summary>Text as markup that shows exactly the text: nothing in it is a mark. For text the program quotes, such as a received message. '<' and '>' get their
		///escape character '&'; a '*' or '#' that would start a list gets a {{nbsp}} before it; the double characters of the other marks ([[, ]], {|, |} and the ones of
		///{{nbsp}}) have no escape and get a zero-width space between them. A character XML can't hold becomes a space, and a line that ends with '\r' alone ends with both characters. TranslateToXhtml never throws for the result.</summary>
		public static string ToPlainMarkup(string text) {
			Meth.NoCheckMiddleTierRole();
			text=text??"";
			StringBuilder stringBuilder=new StringBuilder(text.Length+16);
			for(int i=0;i<text.Length;i++) {
				char c=text[i];
				char charNext=i+1<text.Length ? text[i+1] : ' ';
				if(XmlConvert.IsXmlSurrogatePair(charNext,c)) {
					stringBuilder.Append(c).Append(charNext);
					i++;
					continue;
				}
				if(!XmlConvert.IsXmlChar(c)) {
					stringBuilder.Append(' ');
					continue;
				}
				if(c=='\r' && charNext!='\n') {
					stringBuilder.Append("\r\n");
					continue;
				}
				bool isLineStart=i==0 || text[i-1]=='\n' || text[i-1]=='\r';
				if(isLineStart && (c=='*' || c=='#')) {
					stringBuilder.Append(MARK_NBSP);
				}
				if(c=='<' || c=='>') {
					stringBuilder.Append('&');
				}
				stringBuilder.Append(c);
				if((c=='[' && charNext=='[') || (c==']' && charNext==']') || (c=='{' && charNext=='|') || (c=='|' && charNext=='}')
					|| string.CompareOrdinal(text,i,MARK_NBSP,0,MARK_NBSP.Length)==0)
				{
					stringBuilder.Append(ZERO_WIDTH_SPACE);
				}
			}
			return stringBuilder.ToString();
		}

		///<summary>ToPlainMarkup for a value that is filled into markup, such as a patient's name into a template, after textBefore. The value stands between marks of
		///the template, so each of its own [ ] { | } gets a zero-width space on both sides, also a '!' before another one and a '!' or '&' at its end; a '*' or '#' at its
		///start gets a {{nbsp}} only where a line or a cell of a table's row starts. Inside a tag, and in the name part of [[img:...]], [[color:...| and [[font:...|, a line
		///break is a space, and a quotation mark must not end the attribute: in an address (href, src) both kinds are written as %22 and %27, elsewhere the one that would
		///end it is the typographic one, for markup has no escape for it.</summary>
		public static string ToPlainMarkupValue(string value,string textBefore) {
			Meth.NoCheckMiddleTierRole();
			string text=Regex.Replace(value,@"[\[\]{|}]|!(?=!|\z)|&\z",ZERO_WIDTH_SPACE+"$0"+ZERO_WIDTH_SPACE);
			text=Regex.Replace(text,ZERO_WIDTH_SPACE+"+",ZERO_WIDTH_SPACE.ToString());
			Match matchTag=Regex.Match(textBefore,@"(?<!&)<(?:[^<>]|&[<>])*\z",RegexOptions.RightToLeft);
			bool isInMarkName=Regex.IsMatch(textBefore,@"\[\[(?:img:(?:(?!\]\]).)*|(?:color|font):(?:(?!\]\]|\|).)*)\z",RegexOptions.Singleline);
			if(!matchTag.Success && !isInMarkName) {
				return IsAtLineStart(textBefore) ? ToPlainMarkup(text) : ToPlainMarkup(" "+text).Substring(1);
			}
			text=Regex.Replace(text,@"\r\n|\r|\n"," ");
			text=ToPlainMarkup(" "+text).Substring(1);
			Match matchAttribute=Regex.Match(matchTag.Value,@"([\w:-]+)\s*=\s*([""'])(?:(?!\2).)*\z",RegexOptions.Singleline);
			if(!isInMarkName && matchAttribute.Success && matchAttribute.Groups[1].Value.ToLowerInvariant().In("href","src")) {
				return text.Replace("\"","%22").Replace("'","%27");
			}
			string quote=isInMarkName ? "\"" : matchAttribute.Groups[2].Value;//"" outside an attribute's value
			if(quote!="'") {
				text=text.Replace('"','\u201D');
			}
			return quote=="\"" ? text : text.Replace('\'','\u2019');
		}

		///<summary>True where a '*' or '#' would start a list. Tags beside the value may be filled in later, with nothing.</summary>
		private static bool IsAtLineStart(string textBefore) {
			if(Regex.IsMatch(textBefore,@"(\A|[\r\n])(\[\w+\])*\z",RegexOptions.RightToLeft)) {
				return true;
			}
			//A cell of a table's row starts with "|" at the start of a line or with "||". The cells of its header hold no lists.
			int indexTable=textBefore.LastIndexOf("{|\n",StringComparison.Ordinal);
			if(indexTable==-1) {
				indexTable=textBefore.LastIndexOf("{|\r\n",StringComparison.Ordinal);
			}
			if(indexTable==-1 || textBefore.IndexOf("|}",indexTable,StringComparison.Ordinal)!=-1) {
				return false;
			}
			return Regex.IsMatch(textBefore,@"(\n\||\|\|)(\[\w+\])*\z",RegexOptions.RightToLeft);
		}

		///<summary>The text of which markup is the ToPlainMarkup, or null when the markup has a mark of its own.</summary>
		public static string TryGetPlainText(string markup) {
			Meth.NoCheckMiddleTierRole();
			string text=Regex.Replace(markup??"",@"&([<>])|\{\{nbsp\}\}(?=[*#])|(?<=[[\]{|])"+ZERO_WIDTH_SPACE+@"(?=[[\]{|}])","$1");
			return ToPlainMarkup(text)==markup ? text : null;
		}

		///<summary>Surround with try/catch. HTML emails have tables, images, text color, and fonts inserted as markup, which becomes HTML here.
		///canAggregate: inside the e-mail master template.</summary>
		public static string TranslateToXhtml(string markupText,bool canAggregate=true) {
			Meth.NoCheckMiddleTierRole();
			#region Basic Xml Validation
			string s=markupText;
			MatchCollection matches;
			//"<",">", and "&"-----------------------------------------------------------------------------------------------------------
			s=s.Replace("&","&amp;");
			s=s.Replace("&amp;<","&lt;");//because "&" was changed to "&amp;" in the line above.
			s=s.Replace("&amp;>","&gt;");//because "&" was changed to "&amp;" in the line above.
			s="<body>"+s+"</body>";
			XmlDocument doc=new XmlDocument();
			using(StringReader reader=new StringReader(s)) {
				doc.Load(reader);
			}
			#endregion
			#region Validate brackets
			//Looks for replacement strings within markupText in order to find missing closing brackets. Ex: "[[color:... [[img:...]]", "[[file:...", "...[[".
			//This handles allowing nested bracketing implementation in the possible future. Ex: [[font-family:...[[color:...]] ...]]".
			int index=0;
			//Keep track of the start index for all replacement strings that are not 'closed' correctly. Ex: "abc[[def" will have '3' as the only value in the stack.
			Stack<int> stackUnclosedIndices=new Stack<int>();
			while(index+1 < markupText.Length) {
				string str=markupText[index].ToString()+markupText[index+1].ToString();
				if(str=="[[") {//If we find double-open brackets, we store the start location in case it is missing closing brackets.
					stackUnclosedIndices.Push(index);
					index+=2;//We can skip over the double-open brackets since they are not in concern anymore.
					continue;
				}
				else if(str=="]]") {//If we find double-close brackets, we remove the most recent location stored since they are a pair.
					if(stackUnclosedIndices.Count > 0) {
						stackUnclosedIndices.Pop();
					}
					index+=2;
					continue;
				}
				index+=1;
			}
			int end=markupText.Length;
			List<string> listInvalidMarkupStrings=new List<string>();
			while(stackUnclosedIndices.Count > 0) {
				int start=stackUnclosedIndices.Pop();
				int length=end-start;
				string invalidMarkupString=markupText.Substring(start,length);
				if(invalidMarkupString.Length > 50) {
					invalidMarkupString=invalidMarkupString.Substring(0,50)+"...";
				}
				listInvalidMarkupStrings.Add(invalidMarkupString);
				end=start;
			}
			index=0;
			string errorMessage="";
			for(int i=listInvalidMarkupStrings.Count-1;i>=0;i--) {//Display invalid replacement strings found chronologically.
				index+=1;
				errorMessage+="\r\n"+index+": \""+listInvalidMarkupStrings[i]+"\"";
			}
			if(!String.IsNullOrWhiteSpace(errorMessage)) {
				throw new ApplicationException(Lans.g("WikiPages","Invalid markup syntax detected. The following have unclosed brackets:")+errorMessage);
			}
			#endregion
			#region regex replacements
			s=TranslateEmailImages(s);
			//[[color:red|text]]----------------------------------------------------------------------------------------------------------------
			matches = Regex.Matches(s,_odWikiColor,RegexOptions.Singleline);//.*? matches as few as possible.
			foreach(Match match in matches) {
				//string[] paragraphs = match.Value.Split(new string[] { "\n" },StringSplitOptions.None);
				string tempText="<span style=\"color:";
				string[] tokens = match.Value.Split('|');
				if(tokens.Length<2) {//not enough tokens
					continue;
				}
				if(tokens[0].Split(':').Length!=2) {//Must have a color token and a color value seperated by a colon, no more no less.
					continue;
				}
				for(int i=0;i<tokens.Length;i++) {
					if(i==0) {
						tempText+=tokens[0].Split(':')[1]+";\">";//close <span> tag
						continue;
					}
					tempText+=(i>1?"|":"")+tokens[i];
				}
				tempText=tempText.TrimEnd(']');
				tempText+="</span>";
				s=s.Replace(match.Value,tempText);
			}
			//[[font-family:courier|text]]----------------------------------------------------------------------------------------------------------------
			matches = Regex.Matches(s,_odWikiFont,RegexOptions.Singleline);//.*? matches as few as possible.
			foreach(Match match in matches) {
				//string[] paragraphs = match.Value.Split(new string[] { "\n" },StringSplitOptions.None);
				string tempText="<span style=\"font-family:";
				string[] tokens = match.Value.Split('|');
				if(tokens.Length<2) {//not enough tokens
					continue;
				}
				if(tokens[0].Split(':').Length!=2) {//Must have a color token and a color value seperated by a colon, no more no less.
					continue;
				}
				for(int i=0;i<tokens.Length;i++) {
					if(i==0) {
						tempText+=tokens[0].Split(':')[1]+";\">";//close <span> tag
						continue;
					}
					tempText+=(i>1?"|":"")+tokens[i];
				}
				tempText=tempText.TrimEnd(']');
				tempText+="</span>";
				s=s.Replace(match.Value,tempText);
			}
			//table-------------------------------------------------------------------------------------------------------------------------
			//{|
			//!Width="100"|Column Heading 1!!Width="150"|Column Heading 2!!Width=""|Column Heading 3
			//|- 
			//|Cell 1||Cell 2||Cell 3 
			//|-
			//|Cell A||Cell B||Cell C 
			//|}
			//There are many ways to parse this.  Our strategy is to do it in a way that the generated xml is never invalid.
			//As the user types, the above example will frequently be in a state of partial completeness, and the parsing should gracefully continue anyway.
			//rigorous enforcement only happens when validating during a save, not here.
			matches = Regex.Matches(s,_odWikiTable,RegexOptions.Singleline);
			foreach(Match match in matches) {
				//If there isn't a new line before the start of the table markup or after the end, the match group value will be an empty string
				//Tables must start with "'newline'{|" and end with "|}'newline'"
				string tableStrOrig=match.Value;
				StringBuilder strbTable=new StringBuilder();
				string[] lines=tableStrOrig.Split(new string[] { "{|\n","\n|-\n","\n|}" },StringSplitOptions.RemoveEmptyEntries);
				strbTable.AppendLine("<table>");
				List<string> colWidths=new List<string>();
				for(int i=0;i<lines.Length;i++) {
					if(lines[i].StartsWith("!")) {//header
						strbTable.AppendLine("<tr>");
						lines[i]=lines[i].Substring(1);//strips off the leading !
						string[] cells=lines[i].Split(new string[] {"!!"},StringSplitOptions.None);
						colWidths.Clear();
						for(int c=0;c<cells.Length;c++){
							if(Regex.IsMatch(cells[c],@"(Width="")\d+""\|")){//e.g. Width="90"|
								strbTable.Append("<th ");
								string width=cells[c].Substring(7);//90"|Column Heading 1
								width=width.Substring(0,width.IndexOf("\""));//90
								colWidths.Add(width);
								strbTable.Append("Width=\""+width+"\">");
								strbTable.Append(ProcessParagraph(cells[c].Substring(cells[c].IndexOf("|")+1),false));//surround with p tags. Allow CR in header.
								strbTable.AppendLine("</th>");
							}
							else {
								strbTable.Append("<th>");
								strbTable.Append(ProcessParagraph(cells[c],false));//surround with p tags. Allow CR in header.
								strbTable.AppendLine("</th>");
							}
						}
						strbTable.AppendLine("</tr>");
					}
					else if(lines[i].Trim()=="|-"){
						//totally ignore these rows
					}
					else{//normal row
						strbTable.AppendLine("<tr>");
						lines[i]=lines[i].Substring(1);//strips off the leading |
						string[] cells=lines[i].Split(new string[] {"||"},StringSplitOptions.None);
						for(int c=0;c<cells.Length;c++) {
							strbTable.Append("<td Width=\""+colWidths[c]+"\">");
							strbTable.Append(ProcessParagraph(cells[c],true,false));
							strbTable.AppendLine("</td>");
						}
						strbTable.AppendLine("</tr>");
					}
				}
				strbTable.Append("</table>");
				s=s.Replace(tableStrOrig,strbTable.ToString());
			}
			//Unordered List----------------------------------------------------------------------------------------------------------------
			//Instead of using a regex, this will hunt through the rows in sequence.
			//later nesting by running ***, then **, then *
			s=ProcessList(s,"*");
			//numbered list---------------------------------------------------------------------------------------------------------------------
			s=ProcessList(s,"#");
			#endregion regex replacements
			#region paragraph grouping
			StringBuilder strbSnew=new StringBuilder();
			//a paragraph is defined as all text between sibling tags, even if just a \n.
			int iScanInParagraph=0;//scan starting at the beginning of s.  S gets chopped from the start each time we grab a paragraph or a sibiling element.
			//The scanning position represents the verified paragraph content, and does not advance beyond that.
			//move <body> tag over.
			strbSnew.Append("<body>");
			s=s.Substring(6);
			bool startsWithCR=false;//todo: handle one leading CR if there is no text preceding it.
			if(s.StartsWith("\n",StringComparison.Ordinal)) {
				startsWithCR=true;
			}
			string tagName; 
			Match tagCurMatch;
			while(true) {//loop to either construct a paragraph, or to immediately add the next tag to strbSnew.
				iScanInParagraph=s.IndexOf("<",iScanInParagraph,StringComparison.Ordinal);//Advance the scanner to the start of the next tag
				if(iScanInParagraph==-1) {//there aren't any more tags, so current paragraph goes to end of string.  This won't happen
					throw new ApplicationException(Lans.g("WikiPages","No tags found."));
					//strbSnew.Append(ProcessParagraph(s));
				}
				if(s.Substring(iScanInParagraph).StartsWith("</body>",StringComparison.Ordinal)) {
					strbSnew.Append(ProcessParagraph(s.Substring(0,iScanInParagraph),startsWithCR));
					//startsWithCR=false;
					//strbSnew.Append("</body>");
					s="";
					iScanInParagraph=0;
					break;
				}
				tagName="";
				tagCurMatch=Regex.Match(s.Substring(iScanInParagraph),"^<.*?>");//regMatch);//.*? means any char, zero or more, as few as possible
				if(tagCurMatch==null) {
					//shouldn't happen unless closing bracket is missing
					throw new ApplicationException(Lans.g("WikiPages","Unexpected tag:")+" "+s.Substring(iScanInParagraph));
				}
				if(tagCurMatch.Value.Trim('<','>').EndsWith("/",StringComparison.Ordinal)) {
					//self terminating tags NOT are allowed
					//this should catch all non-allowed self-terminating tags i.e. <br />, <inherits />, etc...
					throw new ApplicationException(Lans.g("WikiPages","All elements must have a beginning and ending tag. Unexpected tag:")+" "+s.Substring(iScanInParagraph));
				}
				//Nesting of identical tags causes problems: 
				//<h1><h1>some text</h1></h1>
				//The first <h1> will match with the first </h1>.
				//We don't have time to support this outlier, so we will catch it in the validator when they save.
				//One possible strategy here might be:
				//idxNestedDuplicate=s.IndexOf("<"+tagName+">");
				//if(idxNestedDuplicate<s.IndexOf("</"+tagName+">"){
				//
				//}
				//Another possible strategy might be to use regular expressions.
				tagName=tagCurMatch.Value.Split(new string[] { "<"," ",">" },StringSplitOptions.RemoveEmptyEntries)[0];//works with tags like <i>, <span ...>, and <img .../>
				if(s.IndexOf("</"+tagName+">",StringComparison.Ordinal)==-1) {//this will happen if no ending tag.
					throw new ApplicationException(Lans.g("WikiPages","No ending tag:")+" "+s.Substring(iScanInParagraph));
				}
				switch(tagName){
					case "a":
					case "b":
					case "div":
					case "i": 
					case "span":
						iScanInParagraph=s.IndexOf("</"+tagName+">",iScanInParagraph,StringComparison.Ordinal)+3+tagName.Length;
						continue;//continues scanning this paragraph.
					case "h1": 
					case "h2": 
					case "h3": 
					case "ol": 
					case "ul": 
					case "table":
					case "img"://can NOT be self-terminating
						if(iScanInParagraph==0) {//s starts with a non-paragraph tag, so there is no partially assembled paragraph to process.
							//do nothing
						}
						else {//we are already part way into assembling a paragraph.  
							strbSnew.Append(ProcessParagraph(s.Substring(0,iScanInParagraph),startsWithCR));
							startsWithCR=false;//subsequent paragraphs will not need this
							s=s.Substring(iScanInParagraph);//chop off start of s
							iScanInParagraph=0;
						}
						//scan to the end of this element
						int iScanSibling=s.IndexOf("</"+tagName+">",StringComparison.Ordinal)+3+tagName.Length;
						//tags without a closing tag were caught above.
						//move the non-paragraph content over to s new.
						if(tagName=="img") {//wrap in <p> tags so IE prints properly and rotated images do not overlap other content
							strbSnew.Append(ProcessParagraph(s.Substring(0,iScanSibling),startsWithCR));
						}
						else {
							strbSnew.Append(s.Substring(0,iScanSibling));
						}
						s=s.Substring(iScanSibling);
						//scanning will start a totally new paragraph
						break;
					default:
						iScanInParagraph=s.IndexOf("</"+tagName+">",iScanInParagraph,StringComparison.Ordinal)+3+tagName.Length;
						continue;//continues scanning this paragraph
				}
			}
			strbSnew.Append("</body>");
			#endregion
			#region aggregation
			doc=new XmlDocument();
			using(StringReader reader=new StringReader(strbSnew.ToString())) {
				doc.Load(reader);
			}
			StringBuilder strbOut=new StringBuilder();
			XmlWriterSettings settings=new XmlWriterSettings();
			settings.Indent=true;
			settings.IndentChars="\t";
			settings.OmitXmlDeclaration=true;
			settings.NewLineChars="\n";
			using(XmlWriter writer=XmlWriter.Create(strbOut,settings)) {
				doc.WriteTo(writer);
			}
			//spaces can't be handled prior to this point because &nbsp; crashes the xml parser.
			strbOut.Replace("  ","&nbsp;&nbsp;");//handle extra spaces. 
			strbOut.Replace("<td></td>","<td>&nbsp;</td>");//force blank table cells to show not collapsed
			strbOut.Replace("<th></th>","<th>&nbsp;</th>");//and blank table headers
			strbOut.Replace("{{nbsp}}","&nbsp;");//couldn't add the &nbsp; earlier because 
			strbOut.Replace("<p></p>","<p>&nbsp;</p>");//probably redundant but harmless
			if(canAggregate) {
				return PrefC.GetString(PrefName.EmailMasterTemplate).Replace("@@@body@@@",strbOut.ToString());
			}
			return strbOut.ToString();
			#endregion aggregation
		}

		/// <summary>Uses regex to remove the formatting around OD Markup strings and HTML tags</summary>
		public static string ConvertMarkupToPlainText(string rawText) {
			StringBuilder strb=new StringBuilder(rawText);
			//strip image
			StringTools.RegReplace(strb,@"\[\[img:(?=[^\[\]]*?\]\])|(?<=\[\[img:[^\[\]]*?)\]\]","");
			//strip font
			StringTools.RegReplace(strb,@"\[\[font:[^\[\]]*?\|(?=[^\[\]]*?\]\])|(?<=\[\[font:[^\[\]]*?\|[^\]]*?)\]\]","");
			//strip color
			StringTools.RegReplace(strb,@"\[\[color:[^\[\]]*?\|(?=[^\[\]]*?\]\])|(?<=\[\[color:[^\[\]]*?\|[^\]]*?)\]\]","");
			//strip table
			//Remove headers
			StringTools.RegReplace(strb,@"(?<={\|.*?)!.*?\|(?=.*?\|})"," ",RegexOptions.Singleline);
			//Remove row start
			StringTools.RegReplace(strb,@"(?<={\|.*?)\n\|-(?=.*?\|})|(?<={\|.*?\n)\|(?=.*?\|})"," ",RegexOptions.Singleline);
			//Remove row innards
			StringTools.RegReplace(strb,@"(?<={\|.*?)\|\|(?=.*?\|})"," ",RegexOptions.Singleline);
			//Remove table beginning / end
			StringTools.RegReplace(strb,@"{\|(?=.*?\|})|(?<={\|.*?)\|}","",RegexOptions.Singleline);
			//The regex pattern below will match anything enclosed within "<" and ">". However in markup we use "&" as an escape character
			//for "<" and ">", so we do not want to match "&<" or "&>". We know that this will not perfectly parse all HTML tags, but it is good enough
			//to use for searching.
			StringTools.RegReplace(strb,_htmlTag,"");
			return strb.ToString();
		}

		///<summary>This will get called repeatedly.  prefixChars is, for now, * or #.  Expects s to be mostly processed with the exception of {{nbsp}}s and prefixChars. Returns the text of the full document with the wiki markup for lists converted to HTML. Public for unit testing.</summary>
		public static string ProcessList(string s,string prefixChars){
			string listTag ="";
			string otherPrefixChar="";
			if(prefixChars=="#") {
				listTag="ol";
				otherPrefixChar="*";
			}
			else if(prefixChars=="*") {
				listTag="ul";
				otherPrefixChar="#";
			}
			string[] lines=s.Split("\n",StringSplitOptions.None);//includes empty elements
			bool isWithinListTag=false;//Keep track of when we enter a list tag and have yet to close it.
			for(int i=0;i<lines.Length;i++) {
				if(!lines[i].Contains(prefixChars)) {
					continue;
				}
				lines[i]=lines[i].Replace("\r","");
				//Exactly matches the format of a table row that has been processed most of the way at this point. Each set of parenthesis is a different match group that will be used below for processing prefixchars into ul/ol and li tags. Example: <td Width="100"><p>*1<br/>*2</p></td>
				string patternListsInTable=@"<td Width=""\d+"">(<p>(.+)</p>)</td>";
				StringBuilder stringBuilder=new StringBuilder();
				Match match=Regex.Match(lines[i],patternListsInTable);
				if(match.Success) {//There are list(s) present in table(s)
					//Groups[2] represents the outermost set of parenthesis in the regex above.
					//Example: In a table row like: <td Width="100"><p>*1<br/>*2</p></td>
					//Groups[2] refers to the contents ofthe opening and closing <td> tags, namely <p>*1<br/>*2</p>
					string strCellContent=match.Groups[2].Value.Replace("<br/>","\n");//Newlines are needed for the recursive calls below.
					//Recursively process the content of this table cell.
					strCellContent=ProcessList(strCellContent,prefixChars);
					if(strCellContent.Contains(otherPrefixChar)) {
						strCellContent=ProcessList(strCellContent,otherPrefixChar);
					}
					strCellContent=strCellContent.Replace("\n","<br/>");//But back the <br/>s we removed for the recursion above.
					//We will now have too many <br/>s since there is an implicit <br/> between <li> tags.
					//Reduce those groupings by only 1 so that any intentional formatting is preserved.
					strCellContent=ReduceTagGroupingsByOne(strCellContent,"<br/>");
					lines[i]=lines[i].Replace(match.Groups[2].Value,strCellContent);
				}
				else {//List(s) are present outside of tables
					string line=lines[i];
					//At this point in the markup processing there will be some other tags present in the text we're parsing.
					//The only tags that will cause errors are <body> tags. Trim them off and add them back after we have wrapped the content in li tags.
					bool addEndBodyTag=false;
					bool addStartBodyTag=false;
					if(line.StartsWith("<body>",StringComparison.Ordinal)) {
						line=line.Substring("<body>".Length);
						addStartBodyTag=true;
					}
					if(line.EndsWith("</body>",StringComparison.Ordinal)) {
						line=line.Substring(0,line.Length-"</body>".Length);
						addEndBodyTag=true;
					}
					if(!line.StartsWith(prefixChars,StringComparison.Ordinal)) {
						continue;//This is not a list and simply contains a # or * E.g. Math is #fun.
					}
					line=line.Substring(prefixChars.Length);//Trim off the prefix chars
					//There is CSS code in our master template that does formatting things on the ListItemContent class specifically.
					line="<li><span class=\"ListItemContent\">"+line+"</span></li>";
					//Add the approriate ol/ul tag if this is the beginning of a list (the previous line is not a list item).
					if(i==0 || (i > 0 && !isWithinListTag)) {
						line=$"<{listTag}>{line}";
						isWithinListTag=true;
					}
					//Add the approriate closing ol/ul tag if this is the end of a list (the next line is not a list item).
					if(i==lines.Length-1 || !lines[i+1].StartsWith(prefixChars,StringComparison.Ordinal)) {
						line=$"{line}</{listTag}>";
						isWithinListTag=false;
					}
					//Add in the body tags if we removed them
					if(addStartBodyTag) {
						line="<body>"+line;
					}
					if(addEndBodyTag) {
						line=line+"</body>";
					}
					lines[i]=lines[i].Replace(lines[i],line);
				}
			}
			return string.Join("\n",lines);
		}

		/// <summary>Searches for groups of tags that match the tag passed in repeated 1 to many times. Returns the passed in content with all tag groupings reduced by one tag. Will only match tags that are between list elements (li,ol,ul,/ul,/ol, or /li tags).
		/// Example: <br /><br /> becomes <br />.
		/// Example 2: <br /> becomes empty string.
		/// </summary>
		public static string ReduceTagGroupingsByOne(string content,string tag) {
			if(string.IsNullOrEmpty(content) 
				|| !content.Contains(tag) 
				|| (!content.Contains("<ol>") && !content.Contains("<ul>") && !content.Contains("</ol>") && !content.Contains("</ul>"))) 
			{
				return content;
			}
			//It is possible for the passed in content to contain text that is not bounded by list tags in some way.
			//This text needs to be excluded from any tag replacing so that whatever format the text has is preserved.
			//Reducing tag groupings directly applies to tags within HTML lists (between ol, ul, or li elements).
			int startIndex=content.IndexOf("<ol>");
			if(content.IndexOf("<ul>") > -1 && 
				(startIndex==-1 || content.IndexOf("<ul>") < startIndex)) 
			{
				startIndex=content.IndexOf("<ul>");
			}
			int endIndex=content.LastIndexOf("</ol>");
			if(content.LastIndexOf("</ul>") > -1 && 
				 content.LastIndexOf("</ul>") > endIndex) 
			{
				endIndex=content.LastIndexOf("</ul>");
			}
			string contentInList=content.Substring(startIndex,endIndex+5-startIndex);//+5 to account for the length of a closing </ol> or </ul> tag
			//Split the list content by tag. We will be looking for empty entries between tags, and replacing the count of tag with the count of empty entries.
			//This effectively reduces tag count by 1 for all tag groupings.
			//Example: <br><br> split by <br> => "" which is 1 less than the number of <br> tags present.
			string[] strArrayContents=contentInList.Split(tag,StringSplitOptions.None);
			for(int i = 0;i < strArrayContents.Length;i++) {
				if(strArrayContents[i].IsNullOrEmpty()) {
					strArrayContents[i]=tag;//Replace the tags that were removed by the split above, so that the count of tags will be reduced.
				}
			}
			content=content.Replace(contentInList,string.Join("",strArrayContents));
			return content;
		}

		///<summary>This will wrap the text in p tags as well as handle internal carriage returns.  startsWithCR is only used on the first paragraph 
		///for the unusual case where the entire content starts with a CR.  This prevents stripping it off.</summary>
		private static string ProcessParagraph(string paragraph,bool startsWithCR,bool removeTrailingCR=true) {
			if(paragraph.StartsWith("\n",StringComparison.Ordinal) && !startsWithCR) {
				paragraph=paragraph.Substring(1);
			}
			if(paragraph=="") {//this must come after the first CR is stripped off, but before the ending CR is stripped off.
				return "";
			}
			if(paragraph.EndsWith("\n",StringComparison.Ordinal) && removeTrailingCR) {//trailing CR remove
				paragraph=paragraph.Substring(0,paragraph.Length-1);
			}
			string strP="";
			//images rotated 90 and 270 degrees need their paragraph to be sized correctly
			if(paragraph.StartsWith("<img") && (paragraph.Contains("transform:rotate(90") || paragraph.Contains("transform:rotate(270"))) {
				strP+="<p";
				strP+=" style=\"";
				List<string> listHeightAndWidth=paragraph.Split(' ').Where(x=>x.StartsWith("height") || x.StartsWith("width")).ToList();
				for(int i=0;i<listHeightAndWidth.Count;i++) {
					listHeightAndWidth[i]=listHeightAndWidth[i].Replace('=',':').Replace("\"","");
					//width and height will swap so paragraph is the right dimensions to hold the rotated image
					if(listHeightAndWidth[i].StartsWith("height")) {
						listHeightAndWidth[i]=listHeightAndWidth[i].Replace("height","width");
					}
					else {
						listHeightAndWidth[i]=listHeightAndWidth[i].Replace("width","height");
					}
					strP+=listHeightAndWidth[i]+";";
				}
				strP+="\">";
			}
			else{
				strP+="<p>";
			}
			//if the paragraph starts with any number of spaces followed by a tag such as <b> or <span>, then we need to force those spaces to show.
			if(paragraph.StartsWith(' ') && paragraph.TrimStart(' ').StartsWith('<')) {
				paragraph="{{nbsp}}"+paragraph.Substring(1);//this will later be converted to &nbsp;
			}
			paragraph=paragraph.Replace("\n","<br/>");//We tried </p><p>, but that didn't allow bold, italic, or color to span lines.
			paragraph=strP+paragraph+"</p>";//surround paragraph with tags
			paragraph=paragraph.Replace("<p> ","<p>{{nbsp}}");//spaces at the beginnings of paragraphs
			paragraph=paragraph.Replace("<br/> ","<br/>{{nbsp}}");//spaces at beginnings of lines
			paragraph=paragraph.Replace("<br/></p>","<br/>{{nbsp}}</p>");//have a cr show if it's at the end of a paragraph
			return paragraph;
		}

	}

}
