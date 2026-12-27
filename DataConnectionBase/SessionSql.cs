// SPEED step 1 (docs/specs/speed.md, section 2): which SQL texts leave nothing behind in their database connection, so that the connection can be
// used again without a reset, which costs a trip of its own. A list of what is allowed: anything else keeps the reset.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;

namespace DataConnectionBase {
	///<summary>Reads a command's SQL outside its quotes and comments.</summary>
	public static class SessionSql {
		///<summary>The statements that may be plain. CALL, CREATE, DROP, SET, LOCK, START, USE, PREPARE, HANDLER and everything else are not.</summary>
		private static readonly string[] _arrayStatements=new[] { "SELECT","INSERT","UPDATE","DELETE","REPLACE","SHOW","WITH" };
		///<summary>Words that take, leave or read something of the session, wherever they stand. A column of that name only costs the reset.</summary>
		private static readonly string[] _arrayWordsOfSession=new[] { "GET_LOCK","RELEASE_LOCK","RELEASE_ALL_LOCKS","IS_USED_LOCK","IS_FREE_LOCK","LAST_INSERT_ID","LASTVAL",
			"FOUND_ROWS","SQL_CALC_FOUND_ROWS","ROW_COUNT","IDENTITY","INSERT_ID","WARNING_COUNT","ERROR_COUNT" };
		///<summary>SHOW WARNINGS and SHOW ERRORS tell of the statement before.</summary>
		private static readonly string[] _arrayWordsOfShow=new[] { "WARNINGS","ERRORS" };

		///<summary>True when the command neither changes the session of its connection nor reads what an earlier command left there: every statement is one of
		///_arrayStatements, without a user variable (@x that is not in parameterNames), without a word of the session, and without a comment that the server
		///executes. False for a text whose quotes or comments do not end, and for one without a statement.</summary>
		public static bool IsPlain(string command,IEnumerable<string> parameterNames=null) {
			if(string.IsNullOrEmpty(command)) {
				return false;
			}
			ReadOnlySpan<char> text=command;
			bool isStart=true;//the next word begins a statement
			bool isShow=false;
			bool hasStatement=false;
			int i=0;
			while(i<text.Length) {
				char c=text[i];
				if(c=='\'' || c=='"' || c=='`') {
					i=SkipQuoted(text,i);
					if(i<0 || isStart) {
						return false;
					}
				}
				else if(c=='#' || (c=='-' && i+1<text.Length && text[i+1]=='-' && (i+2==text.Length || text[i+2]<=' '))) {
					int length=text.Slice(i).IndexOf('\n');
					i=length<0 ? text.Length : i+length+1;
				}
				else if(c=='/' && i+1<text.Length && text[i+1]=='*') {
					ReadOnlySpan<char> comment=text.Slice(i+2);
					int length=comment.IndexOf("*/");
					if(length<0 || comment.StartsWith("!") || comment.StartsWith("M!",StringComparison.OrdinalIgnoreCase)) {//the server executes /*! and /*M!
						return false;
					}
					i+=length+4;
				}
				else if(c=='@') {
					if(i+1<text.Length && text[i+1]=='@') {//a setting of the server, read
						i+=2;
						continue;
					}
					int length=LengthOfWord(text.Slice(i+1));
					if(length==0 || !IsParameter(text.Slice(i+1,length),parameterNames)) {
						return false;
					}
					i+=length+1;
				}
				else if(c==';') {
					isStart=true;
					i++;
				}
				else if(IsOfWord(c)) {
					int length=LengthOfWord(text.Slice(i));
					ReadOnlySpan<char> word=text.Slice(i,length);
					if(isStart) {
						if(!IsOneOf(word,_arrayStatements)) {
							return false;
						}
						isStart=false;
						hasStatement=true;
						isShow=word.Equals("SHOW",StringComparison.OrdinalIgnoreCase);
					}
					else if(IsOneOf(word,_arrayWordsOfSession) || (isShow && IsOneOf(word,_arrayWordsOfShow))) {
						return false;
					}
					i+=length;
				}
				else {
					if(isStart && c>' ' && c!='(') {
						return false;
					}
					i++;
				}
			}
			return hasStatement;
		}

		///<summary>Whether the command changes a setting of the server for everybody (SET GLOBAL): a connection made before has the old value.</summary>
		public static bool ChangesServer(string command) {
			return command!=null && command.Contains("GLOBAL",StringComparison.OrdinalIgnoreCase) && !IsPlain(command)
				&& System.Text.RegularExpressions.Regex.IsMatch(command,@"\bSET\b[^;]*\bGLOBAL\b",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
		}

		///<summary>The index after the closing quote, or -1. A backslash takes the next character with it (sql_mode is blank), but not in an identifier's back quotes; a quote written twice stays inside.</summary>
		private static int SkipQuoted(ReadOnlySpan<char> text,int start) {
			char quote=text[start];
			int i=start+1;
			while(i<text.Length) {
				int length=quote=='`' ? text.Slice(i).IndexOf(quote) : text.Slice(i).IndexOfAny(quote,'\\');
				if(length<0) {
					return -1;
				}
				i+=length;
				if(text[i]=='\\') {
					i+=2;
				}
				else if(i+1<text.Length && text[i+1]==quote) {
					i+=2;
				}
				else {
					return i+1;
				}
			}
			return -1;
		}

		private static bool IsParameter(ReadOnlySpan<char> name,IEnumerable<string> parameterNames) {
			if(parameterNames==null) {
				return false;
			}
			foreach(string parameterName in parameterNames) {
				if(name.Equals(parameterName.AsSpan().TrimStart('@'),StringComparison.OrdinalIgnoreCase)) {
					return true;
				}
			}
			return false;
		}

		private static bool IsOneOf(ReadOnlySpan<char> word,string[] arrayWords) {
			foreach(string x in arrayWords) {
				if(word.Equals(x,StringComparison.OrdinalIgnoreCase)) {
					return true;
				}
			}
			return false;
		}

		private static int LengthOfWord(ReadOnlySpan<char> text) {
			int i=0;
			while(i<text.Length && IsOfWord(text[i])) {
				i++;
			}
			return i;
		}

		private static bool IsOfWord(char c) {
			return char.IsLetterOrDigit(c) || c=='_' || c=='$';
		}
	}
}
