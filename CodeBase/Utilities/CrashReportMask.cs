// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 3): what of an exception's words may leave the computer with the copy of a crash report. A message can quote what a user typed: a patient's name,
// a file named after a patient, a value of the database. The report on the computer has it whole.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CodeBase {
	///<summary>Rather too much is taken out than too little.</summary>
	public static class CrashReportMask {
		public const string TextLeftOut="(left out of this copy; the report on the computer has it)";
		private const string HIDDEN="...";
		private const int LENGTH_MAX=4000;
		private static readonly TimeSpan _timeoutRegex=TimeSpan.FromSeconds(1);
		///<summary>What .NET puts at the end without quotation marks.</summary>
		private static readonly Regex _regexRest=new Regex(@"(\b(?:value|key)\s*:|\bActual value was\b).*$",RegexOptions.IgnoreCase|RegexOptions.Singleline|RegexOptions.CultureInvariant,_timeoutRegex);
		///<summary>Where in a JSON text .NET stopped: the names in it can be values, and only some stand between marks. Without an end the rest goes.</summary>
		private static readonly Regex _regexJsonPath=new Regex(@"(\bPath\s*:)\s*\$(?:.*(?=\s\|\sLineNumber:)|.*$)",RegexOptions.Singleline|RegexOptions.CultureInvariant,_timeoutRegex);
		private static readonly Regex _regexAddress=new Regex(@"\b([a-z][a-z0-9+.\-]{1,15})://[^\r\n]*",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,_timeoutRegex);
		///<summary>A path without quotation marks may have spaces, so nobody can say where it ends: the rest of the line goes with it.</summary>
		private static readonly Regex _regexPath=new Regex(@"(?:\b[a-z]:[\\/]|\\\\|[^\s\\]*\\)[^\r\n]*",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,_timeoutRegex);
		private static readonly Regex _regexFile=new Regex(@"[^\r\n:;]*\.(?:pdf|jpe?g|png|gif|bmp|tiff?|dcm|docx?|xlsx?|rtf|txt|xml|csv|zip|eml|msg|hl7|html?|mp[34]|wav)\b",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,_timeoutRegex);
		private static readonly Regex _regexEmail=new Regex(@"[^\s@<>()]+@[^\s@<>()]+",RegexOptions.CultureInvariant,_timeoutRegex);
		///<summary>The names of types and of libraries stay: they are what is looked for.</summary>
		private static readonly Regex _regexTypeName=new Regex(@"^(?:System|Microsoft|MS|OpenPms\w*|CodeBase|DataConnectionBase|WpfControls\w*)(?:\.[A-Za-z_][\w`+]*)+(?:, (?:Version|Culture|PublicKeyToken)=[\w.]+)*$",
			RegexOptions.CultureInvariant,_timeoutRegex);

		///<summary>The messages of .NET's that are kept. {any} is a value, which goes; {type} the name of a type of .NET's or of the program's; {param} the name of an argument, or nothing. Every other message is left
		///out, whoever made it: many of .NET's have a value without a mark ("Couldn't store &lt;Smith&gt; in LName Column.", "Smith is not a valid value for Int32.").</summary>
		private static readonly string[] _arrayKept=new[] {
			"Object reference not set to an instance of an object.",
			"Index was outside the bounds of the array.",
			"Index was out of range. Must be non-negative and less than the size of the collection.{param}",
			"Index was out of range. Must be non-negative and less than or equal to the size of the collection.{param}",
			"Index must be within the bounds of the List.{param}",
			"Index and length must refer to a location within the string.{param}",
			"startIndex cannot be larger than length of string.{param}",
			"Offset and length were out of bounds for the array or count is greater than the number of elements from index to the end of the source collection.",
			"Non-negative number required.{param}",
			"Specified argument was out of the range of valid values.{param}",
			"Value cannot be null.{param}",
			"Value does not fall within the expected range.",
			"Collection was modified; enumeration operation may not execute.",
			"Collection was modified after the enumerator was instantiated.",
			"Operations that change non-concurrent collections must have exclusive access. A concurrent update was performed on this collection and corrupted its state. The collection's state is no longer correct.",
			"Sequence contains no elements","Sequence contains no matching element","Sequence contains more than one element","Sequence contains more than one matching element",
			"Nullable object must have a value.",
			"Operation is not valid due to the current state of the object.",
			"The given key '{any}' was not present in the dictionary.",
			"An item with the same key has already been added. Key: {any}",
			"Unable to cast object of type '{type}' to type '{type}'.",
			"Specified cast is not valid.",
			"The input string '{any}' was not in a correct format.",
			"Input string was not in a correct format.",
			"Arithmetic operation resulted in an overflow.",
			"Attempted to divide by zero.",
			"Exception of type '{type}' was thrown.",
			"Insufficient memory to continue the execution of the program.",
			"Array dimensions exceeded supported range.",
			"Attempted to read or write protected memory. This is often an indication that other memory is corrupt.",
			"Specified method is not supported.",
			"The method or operation is not implemented.",
			"The type initializer for '{type}' threw an exception.",
			"Exception has been thrown by the target of an invocation.",
			"One or more errors occurred.",
			"The operation has timed out.","The operation was canceled.","A task was canceled.",
			"Cannot access a disposed object.",
			"Cannot access a disposed object.\r\nObject name: '{type}'.",
			"Cannot access a disposed object.\r\nObject name: '{any}'.",
			"Cannot access a closed file.","Cannot access a closed Stream.",
			"Could not find file '{any}'.",
			"Could not find a part of the path '{any}'.",
			"Access to the path '{any}' is denied.",
			"The process cannot access the file '{any}' because it is being used by another process.",
			"Cross-thread operation not valid: Control '{any}' accessed from a thread other than the thread it was created on.",
			"Invoke or BeginInvoke cannot be called on a control until the window handle has been created.",
			"The calling thread cannot access this object because a different thread owns it.",
			"This Visual is not connected to a PresentationSource.",
			"Error creating window handle.",
			"Parameter is not valid.","Out of memory.","A generic error occurred in GDI+.",
			"The handle is invalid.",
		};
		///<summary>A text above, and the same as a pattern for the whole message.</summary>
		private static readonly Regex[] _arrayRegexKept=_arrayKept.Select(x => new Regex("^"+Regex.Escape(x)
			.Replace(@"\{any}","(?<any>.*)").Replace(@"\{type}",@"(?:System|Microsoft|MS|OpenPms\w*|CodeBase|DataConnectionBase|WpfControls\w*)(?:\.[A-Za-z_][\w`+]*)+")
			.Replace(@"\{param}",@"(?: \(Parameter '[A-Za-z_]\w{0,39}'\))?")+"$",RegexOptions.Singleline|RegexOptions.CultureInvariant,_timeoutRegex)).ToArray();

		///<summary>For the exceptions whose words the program makes itself from numbers and codes: those, or null. Set at the program's start; the kinds are in the specification.</summary>
		public static Func<Exception,string?>? FuncDescribe { get; set; }

		///<summary>The message as the copy has it.</summary>
		public static string GetMessage(Exception exception) {
			string? text=FuncDescribe?.Invoke(exception);
			if(text!=null) {
				return text;
			}
			try {
				return GetKept(exception.Message);
			}
			catch(RegexMatchTimeoutException) {
				return TextLeftOut;
			}
		}

		private static string GetKept(string? message) {
			if(message==null || message.Length>LENGTH_MAX) {
				return TextLeftOut;
			}
			Match? match=_arrayRegexKept.Select(x => x.Match(message)).FirstOrDefault(x => x.Success);
			if(match==null) {
				return TextLeftOut;
			}
			Group group=match.Groups["any"];
			return group.Success ? message.Substring(0,group.Index)+HIDDEN+message.Substring(group.Index+group.Length) : message;
		}

		///<summary>For the lines of the log and the name of a thread, which the program writes itself: without what stands between quotation marks or brackets, what follows "Value:" or "Key:", the place in a JSON text, addresses, paths, files and e-mail addresses.</summary>
		public static string Mask(string? text) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			try {
				//Cut first: a value that is cut in the middle has lost its closing mark, and goes with the rest of its line.
				string masked=_regexRest.Replace(text!.Length>LENGTH_MAX ? text.Substring(0,LENGTH_MAX) : text,x => x.Groups[1].Value+" "+HIDDEN);
				masked=_regexJsonPath.Replace(masked,x => x.Groups[1].Value+" "+HIDDEN);
				masked=string.Join("\r\n",masked.Replace("\r\n","\n").Split('\n').Select(MaskQuoted));
				masked=_regexAddress.Replace(masked,x => x.Groups[1].Value+"://"+HIDDEN);
				masked=_regexPath.Replace(masked,"(path)");
				masked=_regexFile.Replace(masked,"(file)");
				return _regexEmail.Replace(masked,"(e-mail)");
			}
			catch(RegexMatchTimeoutException) {
				return TextLeftOut;
			}
		}

		private static string MaskQuoted(string line) {
			StringBuilder stringBuilder=new StringBuilder();
			int i=0;
			while(i<line.Length) {
				char closing=GetClosing(line,i);
				if(closing=='\0') {
					stringBuilder.Append(line[i]);
					i++;
					continue;
				}
				stringBuilder.Append(line[i]);
				int end=FindEnd(line,i,closing);
				if(end<0) {//a mark without its other half: nobody knows where the value ends
					return stringBuilder.Append(HIDDEN).ToString();
				}
				string inner=line.Substring(i+1,end-i-1);
				bool isParameter=line[i]=='\'' && line.Substring(0,i).EndsWith("(Parameter ",StringComparison.Ordinal);//.NET's words for the name of an argument
				stringBuilder.Append(isParameter || _regexTypeName.IsMatch(inner) ? inner : HIDDEN).Append(closing);
				i=end+1;
			}
			return stringBuilder.ToString();
		}

		///<summary>What closes the mark at this place; none when it opens nothing. An apostrophe between two letters is no mark.</summary>
		private static char GetClosing(string line,int i) {
			switch(line[i]) {
				case '"':
				case '`':
					return line[i];
				case '\'':
					return IsInWord(line,i) ? '\0' : '\'';
				case '“':
				case '„':
					return '”';
				case '‘':
					return '’';
				case '«':
					return '»';
				case '[':
					return ']';
				default:
					return '\0';
			}
		}

		private static bool IsInWord(string line,int i) {
			return i>0 && i<line.Length-1 && char.IsLetterOrDigit(line[i-1]) && char.IsLetterOrDigit(line[i+1]);
		}

		///<summary>-1 when it isn't closed, or when an odd number of the same marks says that one of them belongs to the value. When the next mark opens another quotation, inside this one, the last mark of the line.</summary>
		private static int FindEnd(string line,int start,char closing) {
			List<int> listEnds=Enumerable.Range(start+1,line.Length-start-1).Where(x => line[x]==closing && !(closing=='\'' && IsInWord(line,x))).ToList();
			if(listEnds.Count==0 || (line[start]==closing && listEnds.Count%2==0)) {
				return -1;
			}
			bool isNested=line[start]==closing && listEnds[0]>start+1 && (char.IsWhiteSpace(line[listEnds[0]-1]) || line[listEnds[0]-1]=='(')
				&& listEnds[0]<line.Length-1 && char.IsLetterOrDigit(line[listEnds[0]+1]);
			return isNested ? listEnds[listEnds.Count-1] : listEnds[0];
		}
	}
}
