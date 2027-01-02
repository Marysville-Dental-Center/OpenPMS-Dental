// The Audit Trail's grid (FormAudit): its columns and the row of each security log entry, here so that they are tested without the window or a
// database (SECLOGHASH, docs/specs/remove-security-log-hash.md). No database access.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDental.UI;

namespace OpenPmsDentalBusiness {
	///<summary>The columns and rows of the Audit Trail (FormAudit.FillGrid). Every row has the grid's default text colour: the program no longer
	///checks the security log's hash, so no entry is drawn in red (SECLOGHASH). The window adds what needs it: the database read, the user names
	///and the window that a double click opens.</summary>
	public static class AuditTrailGrid {
		///<summary>A User Query's text is cut to this many characters in the grid; the entry opens with all of it.</summary>
		public const int USER_QUERY_CHARS=200;

		///<summary>The place of Log Text among the columns.</summary>
		private const int COL_TEXT=6;

		///<summary>The grid's columns in order. translationName is the grid's translation name (FormAudit: "TableAudit").</summary>
		public static List<GridColumn> GetColumns(string translationName) {
			List<GridColumn> listGridColumns=new List<GridColumn>();
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Date"),70,GridSortingStrategy.DateParse));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Time"),60,GridSortingStrategy.DateParse));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Patient"),100));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"User"),70));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Permission"),190));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Computer"),70));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Log Text"),279));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Log Source"),140));
			listGridColumns.Add(new GridColumn(Lans.g(translationName,"Last Edit"),100));
			return listGridColumns;
		}

		///<summary>The Permission column: the permission's name (EnumPermType, or one that only the API knows), and for the module permissions the name of the view they log.</summary>
		public static string GetPermissionText(string permName) {
			switch(permName) {
				case nameof(EnumPermType.ChartModule):
					return "ChartModuleViewed";
				case nameof(EnumPermType.FamilyModule):
					return "FamilyModuleViewed";
				case nameof(EnumPermType.AccountModule):
					return "AccountModuleViewed";
				case nameof(EnumPermType.ImagingModule):
					return "ImagesModuleViewed";
				case nameof(EnumPermType.TPModule):
					return "TreatmentPlanModuleViewed";
				default:
					return permName;
			}
		}

		///<summary>Whether the entry is a User Query: its text is cut in the grid.</summary>
		public static bool IsUserQuery(AuditLine auditLine) {
			return auditLine.PermName==nameof(EnumPermType.UserQuery);
		}

		///<summary>What a double click opens (PARITY-WEB): each column's value of the entry on a line of its own, those without one left out, and the whole text below. It is the text that the list has, with what is masked
		///for this user.</summary>
		public static string GetEntryText(string translationName,AuditLine auditLine,string userName) {
			GridRow row=MakeRow(auditLine,userName);
			List<GridColumn> listGridColumns=GetColumns(translationName);
			System.Text.StringBuilder stringBuilder=new System.Text.StringBuilder();
			for(int i=0;i<listGridColumns.Count;i++) {
				if(i!=COL_TEXT && !string.IsNullOrEmpty(row.Cells[i].Text)) {
					stringBuilder.Append(listGridColumns[i].Heading+": "+row.Cells[i].Text+"\r\n");
				}
			}
			return stringBuilder.Append("\r\n"+auditLine.LogText).ToString();
		}

		///<summary>The row of one entry, in the columns' order. userName is the User column's text (the window has a word for an unknown one). A User Query's
		///text is cut to USER_QUERY_CHARS with an ellipsis. The row keeps the grid's default text colour.</summary>
		public static GridRow MakeRow(AuditLine auditLine,string userName) {
			GridRow row=new GridRow();
			row.Cells.Add(auditLine.LogDateTime.ToShortDateString());
			row.Cells.Add(auditLine.LogDateTime.ToShortTimeString());
			row.Cells.Add(auditLine.PatientText);
			row.Cells.Add(userName);
			row.Cells.Add(GetPermissionText(auditLine.PermName));
			row.Cells.Add(auditLine.CompName);
			string logText=auditLine.LogText;
			if(IsUserQuery(auditLine)) {
				row.Cells.Add(StringTools.Truncate(logText,USER_QUERY_CHARS,hasElipsis:true));
			}
			else {
				row.Cells.Add(logText);
			}
			string logSource=auditLine.SourceName;
			if(logSource=="None") {
				logSource="";
			}
			row.Cells.Add(logSource);
			if(auditLine.DateTPrevious.Year<1880) {
				row.Cells.Add("");
			}
			else {
				row.Cells.Add(auditLine.DateTPrevious.ToString());
			}
			return row;
		}
	}
}
