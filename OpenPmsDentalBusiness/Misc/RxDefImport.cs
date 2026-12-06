// RX-IMPORT (docs/specs/rx-setup-import.md): Rx Setup's Import reads prescription templates from a CSV file. Everything here runs without a
// window or a database: reading the file within its bounds, parsing it (RFC 4180), checking every cell, finding the rows already in the list,
// and writing the new rows through a given insert, so each rule is tested on its own. The file is untrusted input: a file with any bad row
// is refused as a whole, and the log gets the file name and the problem count, never a cell.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness {
	///<summary>One data row of an import file: its row number as a spreadsheet shows it (the header is row 1) and the template it makes.</summary>
	public class RxDefImportRow {
		public int RowNumber;
		public RxDef RxDef=new RxDef();
		///<summary>Set by MarkAlreadyThere: the same as a template already in the list; skipped.</summary>
		public bool IsAlreadyThere;
	}

	///<summary>What reading a file gave: the rows when it can be imported, else the problems (and none of its rows).</summary>
	public class RxDefImportResult {
		public List<RxDefImportRow> ListRows=new List<RxDefImportRow>();
		public List<string> ListProblems=new List<string>();

		public bool IsRefused {
			get { return ListProblems.Count>0; }
		}

		///<summary>The refusal for the user: up to 50 problems, then how many more there are.</summary>
		public string GetRefusalText() {
			StringBuilder stringBuilder=new StringBuilder();
			stringBuilder.Append("The file was not imported; nothing was added. Fix these and import it again:");
			foreach(string problem in ListProblems.Take(RxDefImport.PROBLEMS_SHOWN_MAX)) {
				stringBuilder.Append("\r\n").Append(problem);
			}
			int countMore=ListProblems.Count-RxDefImport.PROBLEMS_SHOWN_MAX;
			if(countMore>0) {
				stringBuilder.Append("\r\n").Append("... and ").Append(countMore.ToString(CultureInfo.InvariantCulture))
					.Append(countMore==1 ? " more problem." : " more problems.");
			}
			return stringBuilder.ToString();
		}
	}

	///<summary>What writing gave: how many were added, and the row that failed (0 when none did).</summary>
	public class RxDefImportWriteResult {
		public int CountAdded;
		public int RowNumberFailed;
	}

	public static class RxDefImport {
		public const int FILE_BYTES_MAX=1048576;
		public const int DATA_ROWS_MAX=2000;
		public const int PROBLEMS_SHOWN_MAX=50;
		///<summary>This package's bound for an imported PatientInstruction (a text column).</summary>
		public const int PATIENT_INSTRUCTION_MAX=4000;
		public const string COLUMN_DRUG="Drug";
		public const string COLUMN_SIG="Sig";
		public const string COLUMN_DISP="Disp";
		public const string COLUMN_REFILLS="Refills";
		public const string COLUMN_NOTES="Notes";
		public const string COLUMN_IS_CONTROLLED="IsControlled";
		public const string COLUMN_IS_PROC_REQUIRED="IsProcRequired";
		public const string COLUMN_PATIENT_INSTRUCTION="PatientInstruction";
		public const string COLUMN_RX_CUI="RxCui";
		///<summary>The columns in the design's order (section 2).</summary>
		public static readonly IReadOnlyList<string> ListColumns=new[] { COLUMN_DRUG,COLUMN_SIG,COLUMN_DISP,COLUMN_REFILLS,COLUMN_NOTES,
			COLUMN_IS_CONTROLLED,COLUMN_IS_PROC_REQUIRED,COLUMN_PATIENT_INSTRUCTION,COLUMN_RX_CUI };

		#region Reading
		///<summary>Reads the file within the size bound, once, and closes it. A refused file gives a result with its one problem.</summary>
		public static RxDefImportResult ReadFile(string path) {
			byte[] arrayBytes;
			try {
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
				if(fileStream.Length>FILE_BYTES_MAX) {
					return Refused("The file is larger than 1 MB.");
				}
				arrayBytes=new byte[fileStream.Length];
				int offset=0;
				while(offset<arrayBytes.Length) {
					int count=fileStream.Read(arrayBytes,offset,arrayBytes.Length-offset);
					if(count==0) {
						break;
					}
					offset+=count;
				}
				if(offset!=arrayBytes.Length) {
					return Refused("The file changed while it was read.");
				}
			}
			catch(IOException ex) {
				return Refused("The file could not be read: "+ex.Message);
			}
			catch(UnauthorizedAccessException) {
				return Refused("The file could not be read: access is denied.");
			}
			return Parse(arrayBytes);
		}

		///<summary>Parses and checks the whole file. Any problem refuses it: the result then has the problems and no rows.</summary>
		public static RxDefImportResult Parse(byte[] arrayBytes) {
			if(arrayBytes.Length>FILE_BYTES_MAX) {
				return Refused("The file is larger than 1 MB.");
			}
			string text;
			try {
				text=new UTF8Encoding(encoderShouldEmitUTF8Identifier:false,throwOnInvalidBytes:true).GetString(arrayBytes);
			}
			catch(DecoderFallbackException) {
				return Refused("The file is not UTF-8 text. Save it as \"CSV UTF-8\".");
			}
			if(text.Length>0 && text[0]=='﻿') {
				text=text.Substring(1);
			}
			List<List<string>> listRecords;
			string? problemParse=TrySplitRecords(text,out listRecords);
			if(problemParse!=null) {
				return Refused(problemParse);
			}
			while(listRecords.Count>0 && listRecords[listRecords.Count-1].Count==1 && listRecords[listRecords.Count-1][0].Trim()=="") {
				listRecords.RemoveAt(listRecords.Count-1);//blank lines at the end of the file
			}
			if(listRecords.Count==0) {
				return Refused("The file is empty: its first row must name the columns.");
			}
			if(listRecords.Count-1>DATA_ROWS_MAX) {
				return Refused("The file has more than "+DATA_ROWS_MAX.ToString(CultureInfo.InvariantCulture)+" rows.");
			}
			RxDefImportResult result=new RxDefImportResult();
			string?[] arrayColumnOfCell=ReadHeader(listRecords[0],result.ListProblems);
			if(result.IsRefused) {
				return result;
			}
			if(listRecords.Count==1) {
				return Refused("The file has no prescription rows under its header.");
			}
			Dictionary<string,int> dictRowFirstByKey=new Dictionary<string,int>(StringComparer.Ordinal);
			for(int i=1;i<listRecords.Count;i++) {
				int rowNumber=i+1;
				List<string> listCells=listRecords[i];
				if(listCells.Count!=arrayColumnOfCell.Length) {
					result.ListProblems.Add("Row "+N(rowNumber)+": "+N(listCells.Count)+" cells; the header has "+N(arrayColumnOfCell.Length)+".");
					continue;
				}
				RxDefImportRow? row=ReadRow(rowNumber,listCells,arrayColumnOfCell,result.ListProblems);
				if(row==null) {
					continue;
				}
				string key=GetKey(row.RxDef);
				if(dictRowFirstByKey.TryGetValue(key,out int rowNumberFirst)) {
					result.ListProblems.Add("Row "+N(rowNumber)+" repeats row "+N(rowNumberFirst)+".");
					continue;
				}
				dictRowFirstByKey[key]=rowNumber;
				result.ListRows.Add(row);
			}
			if(result.IsRefused) {
				result.ListRows.Clear();//a refused file yields no rows to write
			}
			return result;
		}

		///<summary>The column of each header cell; problems for an unknown, unnamed or repeated column and a missing Drug.</summary>
		private static string?[] ReadHeader(List<string> listCells,List<string> listProblems) {
			string?[] arrayColumnOfCell=new string?[listCells.Count];
			HashSet<string> hashSetSeen=new HashSet<string>(StringComparer.Ordinal);
			for(int i=0;i<listCells.Count;i++) {
				string name=listCells[i].Trim();
				string? column=MatchColumn(name);
				if(name=="") {
					listProblems.Add("Row 1, column "+N(i+1)+": a column without a name.");
					continue;
				}
				if(column==null) {
					listProblems.Add("Row 1: unknown column \""+Shorten(name)+"\". The columns are "+string.Join(", ",ListColumns)+".");
					continue;
				}
				if(!hashSetSeen.Add(column)) {
					listProblems.Add("Row 1: the column "+column+" is there twice.");
					continue;
				}
				arrayColumnOfCell[i]=column;
			}
			if(!hashSetSeen.Contains(COLUMN_DRUG)) {
				listProblems.Add("Row 1: the column Drug is missing; every row needs a drug.");
			}
			return arrayColumnOfCell;
		}

		///<summary>The column a header names, ignoring case and spaces; null for none.</summary>
		public static string? MatchColumn(string name) {
			string nameBare=name.Replace(" ","").ToUpperInvariant();
			return ListColumns.FirstOrDefault(x => x.ToUpperInvariant()==nameBare);
		}

		private static RxDefImportRow? ReadRow(int rowNumber,List<string> listCells,string?[] arrayColumnOfCell,List<string> listProblems) {
			int countProblemsBefore=listProblems.Count;
			RxDef rxDef=new RxDef { Drug="",Sig="",Disp="",Refills="",Notes="",PatientInstruction="" };
			for(int i=0;i<listCells.Count;i++) {
				string column=arrayColumnOfCell[i]!;
				string where="Row "+N(rowNumber)+", "+column+": ";
				bool isMultiLine=column==COLUMN_NOTES || column==COLUMN_PATIENT_INSTRUCTION;
				string value=listCells[i].Trim();
				if(isMultiLine) {
					value=value.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
				}
				if(value.Any(x => char.IsControl(x) && !(isMultiLine && (x=='\r' || x=='\n')))) {
					listProblems.Add(where+(isMultiLine ? "a control character; only line breaks are allowed." : "a line break or control character."));
					continue;
				}
				switch(column) {
					case COLUMN_DRUG:
						if(value=="") {
							listProblems.Add(where+"blank; every row needs a drug.");
							continue;
						}
						rxDef.Drug=CheckLength(value,255,where,listProblems);
						break;
					case COLUMN_SIG:
						rxDef.Sig=CheckLength(value,255,where,listProblems);
						break;
					case COLUMN_DISP:
						rxDef.Disp=CheckLength(value,255,where,listProblems);
						break;
					case COLUMN_REFILLS:
						rxDef.Refills=CheckLength(value,30,where,listProblems);
						break;
					case COLUMN_NOTES:
						rxDef.Notes=CheckLength(value,255,where,listProblems);
						break;
					case COLUMN_PATIENT_INSTRUCTION:
						rxDef.PatientInstruction=CheckLength(value,PATIENT_INSTRUCTION_MAX,where,listProblems);
						break;
					case COLUMN_IS_CONTROLLED:
						rxDef.IsControlled=ReadBool(value,where,listProblems);
						break;
					case COLUMN_IS_PROC_REQUIRED:
						rxDef.IsProcRequired=ReadBool(value,where,listProblems);
						break;
					case COLUMN_RX_CUI:
						if(value=="") {
							break;
						}
						if(value.Length>18 || !value.All(x => x>='0' && x<='9')
							|| !long.TryParse(value,NumberStyles.None,CultureInfo.InvariantCulture,out long rxCui))
						{
							listProblems.Add(where+"\""+Shorten(value)+"\" is not a whole number of 0 or more.");
							continue;
						}
						rxDef.RxCui=rxCui;
						break;
				}
			}
			if(listProblems.Count>countProblemsBefore) {
				return null;
			}
			return new RxDefImportRow { RowNumber=rowNumber,RxDef=rxDef };
		}

		private static string CheckLength(string value,int lengthMax,string where,List<string> listProblems) {
			if(value.Length>lengthMax) {
				listProblems.Add(where+N(value.Length)+" characters; at most "+N(lengthMax)+".");
			}
			return value;
		}

		private static bool ReadBool(string value,string where,List<string> listProblems) {
			switch(value.ToUpperInvariant()) {
				case "":
				case "0":
				case "FALSE":
				case "NO":
					return false;
				case "1":
				case "TRUE":
				case "YES":
					return true;
			}
			listProblems.Add(where+"\""+Shorten(value)+"\"; use 1 or 0, true or false, yes or no.");
			return false;
		}

		///<summary>RFC 4180: comma-separated; a field in double quotes may hold commas, quotes (doubled) and line breaks. A row ends at CRLF or
		///LF. A line break at the end of the file does not start a row. Null when the text parses, else the problem.</summary>
		public static string? TrySplitRecords(string text,out List<List<string>> listRecords) {
			listRecords=new List<List<string>>();
			List<string> listCells=new List<string>();
			StringBuilder stringBuilder=new StringBuilder();
			bool isQuoted=false;
			bool wasQuoted=false;//the field was quoted and its closing quote seen: only a comma or a row end may follow
			bool isFieldStarted=false;
			int i=0;
			while(i<text.Length) {
				char c=text[i];
				if(isQuoted) {
					if(c=='"') {
						if(i+1<text.Length && text[i+1]=='"') {
							stringBuilder.Append('"');
							i+=2;
							continue;
						}
						isQuoted=false;
						wasQuoted=true;
						i++;
						continue;
					}
					stringBuilder.Append(c);
					i++;
					continue;
				}
				if(c==',') {
					listCells.Add(stringBuilder.ToString());
					stringBuilder.Clear();
					wasQuoted=false;
					isFieldStarted=true;
					i++;
					continue;
				}
				if(c=='\r' || c=='\n') {
					listCells.Add(stringBuilder.ToString());
					stringBuilder.Clear();
					listRecords.Add(listCells);
					if(listRecords.Count>DATA_ROWS_MAX+1) {
						return "The file has more than "+DATA_ROWS_MAX.ToString(CultureInfo.InvariantCulture)+" rows.";
					}
					listCells=new List<string>();
					wasQuoted=false;
					isFieldStarted=false;
					i+=(c=='\r' && i+1<text.Length && text[i+1]=='\n') ? 2 : 1;
					continue;
				}
				if(wasQuoted) {
					return "Row "+N(listRecords.Count+1)+": text after a closing quote; a quote inside a quoted cell is written twice (\"\").";
				}
				if(c=='"') {
					if(stringBuilder.Length>0) {
						return "Row "+N(listRecords.Count+1)+": a quote inside a cell that does not start with one; put the cell in quotes and write "
							+"the quote twice (\"\").";
					}
					isQuoted=true;
					isFieldStarted=true;
					i++;
					continue;
				}
				stringBuilder.Append(c);
				isFieldStarted=true;
				i++;
			}
			if(isQuoted) {
				return "Row "+N(listRecords.Count+1)+": a quoted cell is not closed before the end of the file.";
			}
			if(isFieldStarted || stringBuilder.Length>0 || listCells.Count>0) {
				listCells.Add(stringBuilder.ToString());
				listRecords.Add(listCells);
			}
			return null;
		}
		#endregion Reading

		#region Already there
		///<summary>Marks the rows that are the same as a template already in the list: every imported column, trimmed, compared ordinally.</summary>
		public static void MarkAlreadyThere(List<RxDefImportRow> listRows,IEnumerable<RxDef> enumerableRxDefsExisting) {
			HashSet<string> hashSetKeys=new HashSet<string>(enumerableRxDefsExisting.Select(x => GetKey(Normalize(x))),StringComparer.Ordinal);
			foreach(RxDefImportRow row in listRows) {
				row.IsAlreadyThere=hashSetKeys.Contains(GetKey(row.RxDef));
			}
		}

		///<summary>A template already in the list as the import reads a cell: trimmed, line breaks as CRLF in the multi-line columns.</summary>
		private static RxDef Normalize(RxDef rxDef) {
			return new RxDef {
				Drug=(rxDef.Drug??"").Trim(),
				Sig=(rxDef.Sig??"").Trim(),
				Disp=(rxDef.Disp??"").Trim(),
				Refills=(rxDef.Refills??"").Trim(),
				Notes=(rxDef.Notes??"").Trim().Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n"),
				PatientInstruction=(rxDef.PatientInstruction??"").Trim().Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n"),
				IsControlled=rxDef.IsControlled,
				IsProcRequired=rxDef.IsProcRequired,
				RxCui=rxDef.RxCui,
			};
		}

		///<summary>Every imported column, each with its length, so no two different templates share a key.</summary>
		private static string GetKey(RxDef rxDef) {
			StringBuilder stringBuilder=new StringBuilder();
			foreach(string value in new[] { rxDef.Drug,rxDef.Sig,rxDef.Disp,rxDef.Refills,rxDef.Notes,rxDef.PatientInstruction }) {
				string valueNotNull=value??"";
				stringBuilder.Append(valueNotNull.Length.ToString(CultureInfo.InvariantCulture)).Append(':').Append(valueNotNull);
			}
			stringBuilder.Append(rxDef.IsControlled ? '1' : '0').Append(rxDef.IsProcRequired ? '1' : '0')
				.Append(rxDef.RxCui.ToString(CultureInfo.InvariantCulture));
			return stringBuilder.ToString();
		}
		#endregion Already there

		#region Writing
		///<summary>Adds the rows not already there, in file order, each through actionInsert (RxDefs.Insert, as Add New). Stops at the first
		///failure: rows already there are skipped, so importing again after fixing the cause adds the rest. Only database errors are caught; the
		///log gets the row number and the error's type and number, never its message (it can quote a value).</summary>
		public static RxDefImportWriteResult Write(List<RxDefImportRow> listRows,Action<RxDef> actionInsert) {
			RxDefImportWriteResult writeResult=new RxDefImportWriteResult();
			foreach(RxDefImportRow row in listRows.Where(x => !x.IsAlreadyThere)) {
				try {
					actionInsert(row.RxDef);
				}
				catch(Exception ex) when(ex is MySqlConnector.MySqlException || ex is ApplicationException) {
					string code=ex is MySqlConnector.MySqlException mySqlException ? " "+((int)mySqlException.ErrorCode).ToString(CultureInfo.InvariantCulture) : "";
					CodeBase.Logger.WriteLine("Rx Setup import: row "+N(row.RowNumber)+" was not added ("+ex.GetType().Name+code+"); "
						+N(writeResult.CountAdded)+" added before it.","RxImport");
					writeResult.RowNumberFailed=row.RowNumber;
					return writeResult;
				}
				writeResult.CountAdded++;
			}
			return writeResult;
		}

		///<summary>The security log entry after an import (Setup). Only the file's name, never its folder.</summary>
		public static string GetLogText(int countAdded,string path) {
			return "Rx Setup: imported "+N(countAdded)+" prescription "+(countAdded==1 ? "template" : "templates")+" from "+Path.GetFileName(path);
		}

		///<summary>The log line of a refused file: its name and the problem count, never a cell.</summary>
		public static string GetLogTextRefused(int countProblems,string path) {
			return "Rx Setup import refused "+Path.GetFileName(path)+": "+N(countProblems)+(countProblems==1 ? " problem." : " problems.");
		}
		#endregion Writing

		private static RxDefImportResult Refused(string problem) {
			RxDefImportResult result=new RxDefImportResult();
			result.ListProblems.Add(problem);
			return result;
		}

		private static string N(int number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>A cell quoted in a problem: at most 40 characters. The refusal is shown to the user who chose the file, never logged.</summary>
		private static string Shorten(string value) {
			return value.Length<=40 ? value : value.Substring(0,40)+"...";
		}
	}
}
