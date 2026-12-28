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
	///and the double-click action of a User Query row.</summary>
	public static class AuditTrailGrid {
		///<summary>A User Query's text is cut to this many characters in the grid; a double click shows all of it.</summary>
		public const int USER_QUERY_CHARS=200;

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

		///<summary>The Permission column: the permission's name, and for the module permissions the name of the view they log.</summary>
		public static string GetPermissionText(EnumPermType permType) {
			switch(permType) {
				case EnumPermType.ChartModule:
					return "ChartModuleViewed";
				case EnumPermType.FamilyModule:
					return "FamilyModuleViewed";
				case EnumPermType.AccountModule:
					return "AccountModuleViewed";
				case EnumPermType.ImagingModule:
					return "ImagesModuleViewed";
				case EnumPermType.TPModule:
					return "TreatmentPlanModuleViewed";
				default:
					return permType.ToString();
			}
		}

		///<summary>The row of one entry, in the columns' order. userName is the User column's text (the window looks the user up). A User Query's
		///text is cut to USER_QUERY_CHARS with an ellipsis. The row keeps the grid's default text colour.</summary>
		public static GridRow MakeRow(SecurityLog securityLog,string userName) {
			GridRow row=new GridRow();
			row.Cells.Add(securityLog.LogDateTime.ToShortDateString());
			row.Cells.Add(securityLog.LogDateTime.ToShortTimeString());
			row.Cells.Add(securityLog.PatientName);
			row.Cells.Add(userName);
			row.Cells.Add(GetPermissionText(securityLog.PermType));
			row.Cells.Add(securityLog.CompName);
			string logText=AuditTrailText.GetShown(securityLog);
			if(securityLog.PermType==EnumPermType.UserQuery) {
				row.Cells.Add(StringTools.Truncate(logText,USER_QUERY_CHARS,hasElipsis:true));
			}
			else {
				row.Cells.Add(logText);
			}
			string logSource=securityLog.LogSource.ToString();
			if(logSource=="None") {
				logSource="";
			}
			row.Cells.Add(logSource);
			if(securityLog.DateTPrevious.Year<1880) {
				row.Cells.Add("");
			}
			else {
				row.Cells.Add(securityLog.DateTPrevious.ToString());
			}
			return row;
		}
	}
}
