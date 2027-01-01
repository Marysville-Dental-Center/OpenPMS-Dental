// The visit's group note made on arrival (docs/specs/autonote-on-arrival.md; package AUTONOTE-ARRIVE; owner, 2026-12-21: "Yes, build it"). Each
// auto note can name the procedure codes it goes with, as codes and ranges separated by commas (D2330-D2394, D2950), typed in Auto Note Edit.
// The list is kept, tidied as Code Groups tidy theirs, in the fork table autonoteproccode, one row per auto note, and read as Code Groups read
// theirs (ProcCodeRanges).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalBusiness {
	///<summary>An auto note's procedure codes (a row of autonoteproccode): the list, tidied.</summary>
	public class AutoNoteProcCode {
		public long AutoNoteProcCodeNum;
		public long AutoNoteNum;
		public string ProcCodes="";
	}

	public class AutoNoteProcCodes {
		///<summary>The longest list kept.</summary>
		public const int LIST_LENGTH_MAXIMUM=4000;

		#region Rules (no database)
		///<summary>The list as typed, tidied as Code Group Edit tidies a code group's list (ProcCodeRanges.Normalize: spaces removed, empty and
		///repeated items dropped), so both lists read alike: codes and ranges separated by commas, a range two codes with the same letters and
		///as many digits (D2330-D2394). Null when it is refused (a range that runs backwards, a list too long), with the reason in error.</summary>
		public static string? Tidy(string? text,out string error) {
			string? textTidy=ProcCodeRanges.Normalize(text??"",out error);
			if(textTidy==null) {
				return null;
			}
			if(textTidy.Length>LIST_LENGTH_MAXIMUM) {
				error="The list of procedure codes is too long: at most "+LIST_LENGTH_MAXIMUM+" characters.";
				return null;
			}
			return textTidy;
		}

		///<summary>The list as typed with more codes at its end, tidied. A code that the list has, alone or inside a range, is not added again. Null when the list is refused, as by Tidy.</summary>
		public static string? AddCodes(string? text,IEnumerable<string> enumerableProcCodes,out string error) {
			string? textAll=Tidy(text,out error);
			if(textAll==null) {
				return null;
			}
			foreach(string procCode in enumerableProcCodes) {
				if(!ProcCodeRanges.Parse(textAll).Contains(procCode)) {
					textAll+=(textAll=="" ? "" : ",")+procCode;
				}
			}
			return Tidy(textAll,out error);
		}
		#endregion Rules (no database)

		///<summary>Every auto note's list, as stored.</summary>
		public static List<AutoNoteProcCode> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<AutoNoteProcCode>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP: in the API they are a field of the auto note
				return Api.Rows.ApiRows.ListWithText(new Api.Rows.AutoNoteFilter(),nameof(AutoNoteProcCode.ProcCodes)).Where(x => !string.IsNullOrEmpty(x.text)).OrderBy(x => x.row.AutoNoteNum)
					.Select(x => new AutoNoteProcCode { AutoNoteNum=x.row.AutoNoteNum,ProcCodes=x.text! }).ToList();
			}
			DataTable table=DataCore.GetTable("SELECT AutoNoteProcCodeNum,AutoNoteNum,ProcCodes FROM autonoteproccode ORDER BY AutoNoteNum");
			List<AutoNoteProcCode> listAutoNoteProcCodes=new List<AutoNoteProcCode>();
			foreach(DataRow dataRow in table.Rows) {
				listAutoNoteProcCodes.Add(new AutoNoteProcCode {
					AutoNoteProcCodeNum=PIn.Long(dataRow["AutoNoteProcCodeNum"].ToString()),
					AutoNoteNum=PIn.Long(dataRow["AutoNoteNum"].ToString()),
					ProcCodes=PIn.String(dataRow["ProcCodes"].ToString()),
				});
			}
			return listAutoNoteProcCodes;
		}

		///<summary>The auto note's list as typed; empty when it has none.</summary>
		public static string GetForAutoNote(long autoNoteNum) {
			Meth.NoCheckMiddleTierRole();
			return GetAll().FirstOrDefault(x => x.AutoNoteNum==autoNoteNum)?.ProcCodes??"";
		}

		///<summary>Keeps the auto note's list (the caller has tidied it with Tidy); an empty list deletes the auto note's row.</summary>
		public static void Save(long autoNoteNum,string procCodes) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),autoNoteNum,procCodes);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("autonoteproccode");
			string procCodesTrimmed=(procCodes??"").Trim();
			if(procCodesTrimmed=="") {
				DeleteForAutoNote(autoNoteNum);
				return;
			}
			string command="INSERT INTO autonoteproccode (AutoNoteNum,ProcCodes) VALUES ("+POut.Long(autoNoteNum)+","+DbHelper.ParamChar+"paramProcCodes) "
				+"ON DUPLICATE KEY UPDATE ProcCodes="+DbHelper.ParamChar+"paramProcCodes";
			Db.NonQ(command,new OdSqlParameter("paramProcCodes",OdDbType.Text,POut.StringParam(procCodesTrimmed)));
		}

		///<summary>Deletes the auto note's row; called when the auto note is deleted (AutoNotes.Delete).</summary>
		public static void DeleteForAutoNote(long autoNoteNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),autoNoteNum);
				return;
			}
			Api.SetupLists.SetupListCalls.CheckDirect("autonoteproccode");
			DataCore.NonQ("DELETE FROM autonoteproccode WHERE AutoNoteNum="+POut.Long(autoNoteNum));
		}
	}
}
