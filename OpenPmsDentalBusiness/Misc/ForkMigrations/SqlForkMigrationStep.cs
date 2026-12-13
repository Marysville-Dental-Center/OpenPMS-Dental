// SQL fork migration steps (docs/specs/cross-platform-database.md, section 2; package SQL-2): a step written as a plain SQL file,
// db/migrations/<level>_<name>.sql, built into this library as an embedded resource and run by ForkMigrationRunner in one level order with
// the C# steps. tools/sql_steps.py applies the same files with the MariaDB client on any system and splits them by the same rules.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.ForkMigrations {
	///<summary>One fork migration step written as SQL. Its level comes from the file name (yyyyMMddNN), its name from the file's first line when that
	///is a "-- " comment, else from the file name. Apply runs the file's statements in order, each as
	///SET STATEMENT sql_mode='', time_zone='+00:00' FOR the statement, so every statement runs with the session settings tools/sql_steps.py gives its
	///client, whatever the server's defaults. The runner never runs an applied SQL step again, not even with RunAll: SQL cannot see whether an
	///administrator changed what the step wrote since, so a file runs once per database, like the grant steps.</summary>
	public sealed class SqlForkMigrationStep:ForkMigrationStep {
		///<summary>The prefix of the embedded resources that hold SQL steps: the csproj gives each db/migrations/*.sql this logical name plus its file
		///name.</summary>
		public const string RESOURCE_PREFIX="OpenPmsDentalBusiness.ForkMigrations.Sql.";
		///<summary>What each statement is wrapped in. tools/sql_steps.py sends its statements the same way.</summary>
		public const string STATEMENT_PREFIX="SET STATEMENT sql_mode='', time_zone='+00:00' FOR ";
		///<summary>A step file's name: the level, an underscore, lower-case letters, digits and underscores, ".sql" (as tools/sql_steps.py).</summary>
		private static readonly Regex _regexFileName=new Regex(@"^(\d{10})_[a-z0-9_]+\.sql$",RegexOptions.CultureInvariant);
		///<summary>The longest step file read. A step is a handful of statements; anything larger is refused rather than read.</summary>
		public const int MAX_FILE_BYTES=4*1024*1024;

		///<summary>A comment line that gives the log line of the statement after it (Apply): a line that, trimmed and outside a quote, starts with this;
		///the text is the rest of the line, trimmed.</summary>
		public const string LOG_COMMENT_PREFIX="-- log:";
		///<summary>A comment line that gives the step's check (CheckQuery): one SELECT on the rest of the line, before the first statement.</summary>
		public const string CHECK_COMMENT_PREFIX="-- check:";
		///<summary>The most identifiers a refused check names.</summary>
		public const int CHECK_MAX_IDS_SHOWN=50;
		///<summary>Where a log line puts the number of rows the statement changed.</summary>
		public const string LOG_ROWS_PLACEHOLDER="{rows}";

		private readonly long _level;
		private readonly string _name;
		private readonly List<SqlStatement> _listParsed;

		///<summary>The file name, for example 2026112801_api_permission_grants.sql.</summary>
		public string FileName { get; }
		///<summary>The statements, without their final ";" and not yet wrapped (SplitStatements).</summary>
		public IReadOnlyList<string> ListStatements { get; }
		///<summary>For each statement, in order, the log line its "-- log: " comment gives, or null.</summary>
		public IReadOnlyList<string?> ListLogFormats { get; }
		///<summary>The step's "-- check:" SELECT, or null. Every row it returns blocks the whole step: the step refuses to run, before its first
		///statement, naming the count and the first column (an identifier, such as a PatNum; nothing else of the rows).</summary>
		public string? CheckQuery { get; }

		///<summary>One statement of a step file and the log line its "-- log: " comment gives (null without one).</summary>
		public readonly struct SqlStatement {
			public readonly string Text;
			public readonly string? LogFormat;

			public SqlStatement(string text,string? logFormat) {
				Text=text;
				LogFormat=logFormat;
			}
		}

		///<summary>Parses a step from its file name and text. Throws ApplicationException, naming the file, for a bad name or a statement the rules
		///refuse (SplitStatements).</summary>
		public SqlForkMigrationStep(string fileName,string text) {
			Match match=_regexFileName.Match(fileName??"");
			if(!match.Success) {
				throw new ApplicationException("SQL fork migration step "+fileName+": a step is named <level>_<name>.sql, the level being yyyyMMddNN.");
			}
			FileName=fileName!;
			_level=long.Parse(match.Groups[1].Value,System.Globalization.CultureInfo.InvariantCulture);
			if(text.Length>0 && text[0]=='﻿') {
				text=text.Substring(1);
			}
			try {
				_listParsed=Split(text);
			}
			catch(FormatException ex) {
				throw new ApplicationException("SQL fork migration step "+fileName+": "+ex.Message,ex);
			}
			ListStatements=_listParsed.Select(x => x.Text).ToList();
			ListLogFormats=_listParsed.Select(x => x.LogFormat).ToList();
			try {
				CheckQuery=GetCheckQuery(text);
			}
			catch(FormatException ex) {
				throw new ApplicationException("SQL fork migration step "+fileName+": "+ex.Message,ex);
			}
			_name=GetName(fileName!,text);
		}

		public override long Level => _level;

		public override string Name => _name;

		///<summary>Runs the statements in order, each wrapped in STATEMENT_PREFIX. A statement with a "-- log: " comment logs that line, with
		///LOG_ROWS_PLACEHOLDER replaced by the rows it changed, and only when it changed at least one, as the C# steps log what they did; any other
		///statement logs itself and its row count. So a step whose logged statements all change nothing "found nothing to change". Afterwards the
		///context forgets every table it read, since a statement may have changed any of them.</summary>
		public override void CheckBeforeRun() {
			if(CheckQuery==null) {
				return;
			}
			using System.Data.DataTable table=Db.GetTable(STATEMENT_PREFIX+CheckQuery);
			List<string> listIds=table.Rows.Cast<System.Data.DataRow>().Select(x => x[0]?.ToString()??"").ToList();
			string? problem=GetCheckProblem(listIds);
			if(problem!=null) {
				throw new ApplicationException("SQL fork migration step "+FileName+": "+problem);
			}
		}

		public override void Apply(ForkMigrationContext context) {
			foreach(SqlStatement statement in _listParsed) {
				long rows=Db.NonQ(STATEMENT_PREFIX+statement.Text);
				if(statement.LogFormat==null) {
					context.Log(STATEMENT_PREFIX+statement.Text+" -- "+rows.ToString(System.Globalization.CultureInfo.InvariantCulture)+" row(s)");
				}
				else if(rows>0) {
					context.Log(statement.LogFormat.Replace(LOG_ROWS_PLACEHOLDER,rows.ToString(System.Globalization.CultureInfo.InvariantCulture)));
				}
			}
			context.ClearTableCache();
		}

		public override string ToString() {
			return Level+" "+FileName;
		}

		///<summary>The refusal for a check that returned these first-column values, or null when it returned none: the count and at most
		///CHECK_MAX_IDS_SHOWN identifiers.</summary>
		public static string? GetCheckProblem(IReadOnlyList<string> listIds) {
			if(listIds.Count==0) {
				return null;
			}
			string ids=string.Join(", ",listIds.Take(CHECK_MAX_IDS_SHOWN))+(listIds.Count>CHECK_MAX_IDS_SHOWN ? ", ..." : "");
			return "its check found "+listIds.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
				+" row(s) that must be corrected first, so nothing was changed: "+ids+".";
		}

		///<summary>The "-- check:" line's SELECT, or null. Refused (FormatException): a second check line, an empty one, one that is not a SELECT or
		///holds a ";", and one after the first statement (the check guards the whole step).</summary>
		public static string? GetCheckQuery(string text) {
			string? query=null;
			bool hasStatement=false;
			string[] arrayLines=text.Split('\n');
			for(int i=0;i<arrayLines.Length;i++) {
				string trimmed=arrayLines[i].TrimEnd('\r').Trim();
				if(!trimmed.StartsWith(CHECK_COMMENT_PREFIX,StringComparison.Ordinal)) {
					if(trimmed.Length>0 && !trimmed.StartsWith("--",StringComparison.Ordinal) && !trimmed.StartsWith("#",StringComparison.Ordinal)) {
						hasStatement=true;
					}
					continue;
				}
				int lineNum=i+1;
				if(query!=null) {
					throw new FormatException("line "+lineNum+": a second \"-- check:\" line; a step has one.");
				}
				if(hasStatement) {
					throw new FormatException("line "+lineNum+": the \"-- check:\" line comes before the first statement.");
				}
				query=trimmed.Substring(CHECK_COMMENT_PREFIX.Length).Trim();
				if(!query.StartsWith("SELECT ",StringComparison.OrdinalIgnoreCase) || query.Contains(';')) {
					throw new FormatException("line "+lineNum+": a \"-- check:\" line holds one SELECT, without \";\".");
				}
			}
			return query;
		}

		///<summary>The first line's comment text when the file starts with "-- " (trimmed), else the file name without its level and extension.</summary>
		private static string GetName(string fileName,string text) {
			string lineFirst=text.Split('\n')[0].TrimEnd('\r').Trim();
			if(lineFirst.StartsWith("-- ",StringComparison.Ordinal) && lineFirst.Substring(3).Trim().Length>0) {
				return lineFirst.Substring(3).Trim();
			}
			return Path.GetFileNameWithoutExtension(fileName).Substring(11).Replace('_',' ');
		}

		///<summary>Splits a step file into statements, the same way as tools/sql_steps.py:
		///- A statement ends at a ";" outside quotes, which must be the last thing on its line but for white space.
		///- Quotes are ' " and `. Inside ' or " a backslash escapes the next character (sql_mode has no NO_BACKSLASH_ESCAPES); the quote character
		///  closes the quote, so a doubled quote closes and reopens it. A backtick quote has no escape. A quote may span lines.
		///- Outside quotes, a whole line that starts (trimmed) with "-- ", is "--", or starts with "#" is a comment and is dropped. Nothing else is a
		///  comment: a comment after code on a line is refused through the ";" rule or sent with the statement.
		///- Refused (FormatException): code after a ";" on its line (two statements on one line, or a trailing comment); a line ending in ";" inside
		///  an open quote; a DELIMITER line; text or an open quote after the last ";".
		///Each statement is its lines joined with "\n", without the final ";", trimmed. An empty file has no statements; an empty statement (a lone
		///";") is skipped.</summary>
		public static List<string> SplitStatements(string text) {
			return Split(text).Select(x => x.Text).ToList();
		}

		///<summary>SplitStatements, with each statement's log line: a comment line that starts (trimmed) with LOG_COMMENT_PREFIX gives the log line of
		///the statement that ends next (for tools/sql_steps.py it is an ordinary comment). Refused besides SplitStatements' cases: two log comments for
		///one statement, an empty log line, and a log comment with no statement after it.</summary>
		public static List<SqlStatement> Split(string text) {
			List<SqlStatement> listStatements=new List<SqlStatement>();
			StringBuilder stringBuilder=new StringBuilder();
			char quote='\0';
			string? logFormat=null;
			int lineNumLog=0;
			string[] arrayLines=text.Split('\n');
			for(int i=0;i<arrayLines.Length;i++) {
				string line=arrayLines[i].TrimEnd('\r');
				int lineNum=i+1;
				string trimmed=line.Trim();
				if(quote=='\0') {
					if(trimmed.StartsWith(LOG_COMMENT_PREFIX,StringComparison.Ordinal)) {
						if(logFormat!=null) {
							throw new FormatException("line "+lineNum+": a second \"-- log:\" line for one statement (the first is line "+lineNumLog+").");
						}
						logFormat=trimmed.Substring(LOG_COMMENT_PREFIX.Length).Trim();
						if(logFormat.Length==0) {
							throw new FormatException("line "+lineNum+": an empty \"-- log:\" line.");
						}
						lineNumLog=lineNum;
						continue;
					}
					if(trimmed.StartsWith("-- ",StringComparison.Ordinal) || trimmed=="--" || trimmed.StartsWith("#",StringComparison.Ordinal)) {
						continue;
					}
					if(trimmed.StartsWith("DELIMITER",StringComparison.OrdinalIgnoreCase)) {
						throw new FormatException("line "+lineNum+": DELIMITER is a client command; a step holds plain statements.");
					}
				}
				int start=0;
				bool isEnded=false;
				for(int c=0;c<line.Length;c++) {
					char ch=line[c];
					if(quote!='\0') {
						if(ch=='\\' && quote!='`') {
							c++;
							continue;
						}
						if(ch==quote) {
							quote='\0';
						}
						continue;
					}
					if(ch=='\'' || ch=='"' || ch=='`') {
						quote=ch;
						continue;
					}
					if(ch==';') {
						if(line.Substring(c+1).Trim().Length>0) {
							throw new FormatException("line "+lineNum+": a \";\" must end its line (one statement per line end, no comment after it).");
						}
						stringBuilder.Append(line,start,c-start);
						string statement=stringBuilder.ToString().Trim();
						if(statement.Length>0) {
							listStatements.Add(new SqlStatement(statement,logFormat));
							logFormat=null;
						}
						stringBuilder.Clear();
						isEnded=true;
						break;
					}
				}
				if(isEnded) {
					continue;
				}
				if(quote!='\0' && trimmed.EndsWith(";",StringComparison.Ordinal)) {
					throw new FormatException("line "+lineNum+": the line ends in \";\" inside an open quote.");
				}
				stringBuilder.Append(line).Append('\n');
			}
			if(quote!='\0') {
				throw new FormatException("a quote is still open at the end of the file.");
			}
			if(stringBuilder.ToString().Trim().Length>0) {
				throw new FormatException("text after the last \";\": every statement ends with \";\" at the end of a line.");
			}
			if(logFormat!=null) {
				throw new FormatException("line "+lineNumLog+": a \"-- log:\" line with no statement after it.");
			}
			return listStatements;
		}

		///<summary>The SQL steps embedded in the assembly (resources named RESOURCE_PREFIX plus the file name), in file name order. Throws for a bad
		///file, a file larger than MAX_FILE_BYTES, or a file that is not UTF-8.</summary>
		public static List<SqlForkMigrationStep> FromAssembly(Assembly assembly) {
			return ReadTexts(assembly).Select(x => new SqlForkMigrationStep(x.FileName,x.Text)).ToList();
		}

		///<summary>The file names and texts of the SQL steps embedded in the assembly, read and checked as FromAssembly reads them, not parsed.</summary>
		public static List<(string FileName,string Text)> ReadTexts(Assembly assembly) {
			List<(string FileName,string Text)> listTexts=new List<(string FileName,string Text)>();
			List<string> listNames=assembly.GetManifestResourceNames()
				.Where(x => x.StartsWith(RESOURCE_PREFIX,StringComparison.Ordinal))
				.OrderBy(x => x,StringComparer.Ordinal)
				.ToList();
			UTF8Encoding encoding=new UTF8Encoding(encoderShouldEmitUTF8Identifier:false,throwOnInvalidBytes:true);
			foreach(string resourceName in listNames) {
				string fileName=resourceName.Substring(RESOURCE_PREFIX.Length);
				using Stream? stream=assembly.GetManifestResourceStream(resourceName);
				if(stream==null) {
					throw new ApplicationException("SQL fork migration step "+fileName+" cannot be read from "+assembly.GetName().Name+".");
				}
				if(stream.Length>MAX_FILE_BYTES) {
					throw new ApplicationException("SQL fork migration step "+fileName+" is "+stream.Length+" bytes; a step file is at most "+MAX_FILE_BYTES+".");
				}
				using MemoryStream memoryStream=new MemoryStream();
				stream.CopyTo(memoryStream);
				string text;
				try {
					text=encoding.GetString(memoryStream.ToArray());
				}
				catch(DecoderFallbackException ex) {
					throw new ApplicationException("SQL fork migration step "+fileName+" is not UTF-8.",ex);
				}
				listTexts.Add((fileName,text));
			}
			return listTexts;
		}
	}
}
