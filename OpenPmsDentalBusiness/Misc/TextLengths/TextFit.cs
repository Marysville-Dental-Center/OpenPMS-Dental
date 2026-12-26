// TEXT-LENGTHS (docs/specs/text-lengths.md, section 4): how a text the program builds, or takes from another program, is made to fit its column. The database cuts
// a text that is too long without a word, and the OpenPMS API refuses it, so it is shortened here, on purpose, or not at all.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>AtWord for a text people read, WithEnd and FileName for a name whose end must stay, Start for what is compared with what is stored, WholeItems for a list
	///nobody is there to shorten. A text a person typed is never shortened: TextLimits stops them. Stateless.</summary>
	public static class TextFit {
		public const string MARK="...";
		///<summary>The API's code at a field whose text is too long.</summary>
		public const string CODE_TOO_LONG="too_long";
		///<summary>The bytes in UTF-8 a stored file name has at most for the name the file came with, its ending included. The OpenPMS API has the same number. Beside the
		///date and number before it, it fits the column (255 characters), the name of a file (255 characters, on some systems bytes) and, in its folder, a path.</summary>
		public const int FILE_NAME_BYTES=120;
		///<summary>A dot and at most this many characters are a file's ending; anything longer is part of its name. The API's rule too.</summary>
		private const int EXTENSION_CHARS=20;

		#region Texts
		///<summary>The text, or its beginning up to the end of a word with mark after it.</summary>
		public static string AtWord(string? text,ColumnWidth columnWidth,string mark=MARK) {
			if(columnWidth.Fits(text)) {
				return text??"";
			}
			string start=Cut(text!,columnWidth.Max-columnWidth.GetLength(mark),columnWidth.IsBytes);
			if(!char.IsWhiteSpace(text![start.Length])) {
				int indexSpace=start.LastIndexOfAny(new[] { ' ','\t','\r','\n' });
				if(indexSpace>start.Length/2) {//else it is one long word
					start=start.Substring(0,indexSpace);
				}
			}
			return start.TrimEnd()+mark;
		}

		///<summary>The beginning of the text, as the database would store it: for a name or number that is compared with the stored one.</summary>
		public static string Start(string? text,ColumnWidth columnWidth) {
			return columnWidth.Fits(text) ? text??"" : Cut(text!,columnWidth.Max,columnWidth.IsBytes);
		}

		///<summary>For a note that lines are added to by the program: its end, from the beginning of a line, with mark before it. The oldest lines go.</summary>
		public static string Newest(string? text,ColumnWidth columnWidth) {
			if(columnWidth.Fits(text)) {
				return text??"";
			}
			string start=MARK+"\r\n";
			int index=text!.Length;
			long length=columnWidth.GetLength(start);
			while(index>0) {
				int chars=index>1 && char.IsSurrogatePair(text[index-2],text[index-1]) ? 2 : 1;
				length+=columnWidth.GetLength(text.Substring(index-chars,chars));
				if(length>columnWidth.Max) {
					break;
				}
				index-=chars;
			}
			int indexLine=text.IndexOf('\n',index);
			return start+text.Substring(indexLine<0 || indexLine+1>=text.Length ? index : indexLine+1);
		}

		///<summary>start and end joined; when they are too long, start is shortened, never end (a number, what makes the name another one).</summary>
		public static string WithEnd(string? start,string end,ColumnWidth columnWidth) {
			if(columnWidth.Fits(start+end)) {
				return start+end;
			}
			long max=columnWidth.Max-columnWidth.GetLength(end);
			return max<=0 ? end : Cut(start??"",max,columnWidth.IsBytes).TrimEnd()+end;
		}

		///<summary>The items that fit, whole, in their order. For an import, where nobody can choose; a list a person makes is refused instead.</summary>
		public static string WholeItems(IEnumerable<string> listItems,string separator,ColumnWidth columnWidth) {
			string list="";
			foreach(string item in listItems) {
				string listLonger=list=="" ? item : list+separator+item;
				if(!columnWidth.Fits(listLonger)) {
					break;
				}
				list=listLonger;
			}
			return list;
		}

		///<summary>"Sig" is too long to save: it can have 255 characters and has 281. The text itself is never quoted.</summary>
		public static string GetTooLongText(string name,string text,ColumnWidth columnWidth) {
			long max=columnWidth.Max;
			long length=columnWidth.GetLength(text);
			if(columnWidth.IsBytes) {//said in characters, of the kind the text has
				max=(long)(max/((double)length/text.Length));
				length=text.Length;
			}
			return "\""+name+"\" "+Lans.g("TextLimits","is too long to save: it can have")+" "+max.ToString("N0",CultureInfo.CurrentCulture)+" "
				+Lans.g("TextLimits","characters and has")+" "+length.ToString("N0",CultureInfo.CurrentCulture)+". "+Lans.g("TextLimits","Please shorten it.");
		}

		///<summary>The refusal of a text on its way to the API, as the API's own is: 400 validation_failed with the field.</summary>
		public static ApiException MakeTooLong(ApiOperation apiOperation,ColumnWidth columnWidth,string text) {
			string message=GetTooLongText(GetName(columnWidth.Column),text,columnWidth);
			return new ApiException(apiOperation.OperationId,400,"validation_failed","",message) { FieldErrors=new[] { new ApiFieldError(columnWidth.Column,message,CODE_TOO_LONG) } };
		}

		///<summary>The same from the API's refusal of a field (Settings.Steps[1].Subject), whose message has the limit.</summary>
		public static string GetTooLongText(string field,string message) {
			string name=GetName(field.Substring(field.LastIndexOf('.')+1));
			Match match=Regex.Match(message,"[0-9][0-9,]*");
			return "\""+name+"\" "+(match.Success ? Lans.g("TextLimits","is too long to save: it can have")+" "+match.Value+" "+Lans.g("TextLimits","characters.")
				: Lans.g("TextLimits","is too long to save."))+" "+Lans.g("TextLimits","Please shorten it.");
		}

		///<summary>A column's name in words: BankBranch, Bank Branch.</summary>
		private static string GetName(string column) {
			return Regex.Replace(Regex.Replace(column,@"\[[0-9]*\]",""),"(?<=[a-z])(?=[A-Z])"," ");
		}

		///<summary>For a row that comes whole from another system (a lab message, a processor's file), where nobody is there to shorten anything: each text that is longer than its
		///column is cut at the end of a word.</summary>
		public static void FitRow(TableBase row) {
			string table=CrudTableAttribute.GetTableName(row.GetType());
			foreach(FieldInfo fieldInfo in row.GetType().GetFields(BindingFlags.Public|BindingFlags.Instance).Where(x => x.FieldType==typeof(string))) {
				ColumnWidth? columnWidth=ColumnWidths.Find(table,fieldInfo.Name);
				string? text=(string?)fieldInfo.GetValue(row);
				if(columnWidth!=null && !columnWidth.Fits(text)) {
					fieldInfo.SetValue(row,AtWord(text,columnWidth));
				}
			}
		}
		#endregion Texts

		#region File names
		///<summary>The name for a stored file made from the one it came with: characters that no file name or no column can hold become _, and it is at most FILE_NAME_BYTES
		///long, with its ending kept.</summary>
		public static string FileName(string? name) {
			string nameClean=CleanFileName(name);
			string extension=GetExtension(nameClean);
			return FileName(nameClean.Substring(0,nameClean.Length-extension.Length),extension);
		}

		///<summary>The same for a name with an end of its own (a number, an extension), which stays whole and comes on top of the bytes.</summary>
		public static string FileNameWithEnd(string? start,string end) {
			return Cut(CleanFileName(start),FILE_NAME_BYTES,isBytes:true)+CleanFileName(end);
		}

		///<summary>The letters of a patient's name for a file or folder name; maxChars: what is left of the column.</summary>
		public static string FileNameLetters(string? lName,string? fName,int maxChars=FILE_NAME_BYTES) {
			string letters=string.Concat((lName+fName).EnumerateRunes().Where(x => Rune.IsLetter(x)).Select(x => x.IsBmp ? x.ToString() : "_"));
			return Cut(Cut(letters,maxChars,isBytes:false),FILE_NAME_BYTES,isBytes:true);
		}

		///<summary>What Windows does not take in a file name, half a character, and a character beyond U+FFFF, which the columns (utf8mb3) store as another sign, so that the
		///row would name no file: each becomes _.</summary>
		public static string CleanFileName(string? name) {
			char[] arrayInvalid=Path.GetInvalidFileNameChars();
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=0;i<(name??"").Length;i++) {
				char c=name![i];
				bool isPair=i+1<name.Length && char.IsSurrogatePair(c,name[i+1]);
				if(isPair) {
					i++;
				}
				stringBuilder.Append(char.IsSurrogate(c) || arrayInvalid.Contains(c) ? '_' : c);
			}
			return stringBuilder.ToString();
		}

		private static string FileName(string start,string extension) {
			string name=Cut(start,FILE_NAME_BYTES-Encoding.UTF8.GetByteCount(extension),isBytes:true)+extension;
			return name.TrimEnd(' ','.');//Windows drops them, and would not find the file by the stored name
		}

		private static string GetExtension(string name) {
			int indexDot=name.LastIndexOf('.');
			return indexDot<0 || name.Length-indexDot-1>EXTENSION_CHARS ? "" : name.Substring(indexDot);
		}
		#endregion File names

		///<summary>The longest beginning of at most max characters or bytes, never half a character.</summary>
		private static string Cut(string text,long max,bool isBytes) {
			long length=0;
			for(int i=0;i<text.Length;i++) {
				bool isPair=i+1<text.Length && char.IsSurrogatePair(text[i],text[i+1]);
				length+=!isBytes ? 1 : isPair ? 4 : text[i]<0x80 ? 1 : text[i]<0x800 ? 2 : 3;
				if(length>max) {
					return text.Substring(0,i);
				}
				if(isPair) {
					i++;
				}
			}
			return text;
		}
	}
}
