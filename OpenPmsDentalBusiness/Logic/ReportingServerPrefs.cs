// BUGS-PREFERENCES (docs/port-notes/BUGS-PREFERENCES.md): the reporting server's six preferences as one setting, for Preferences, Enterprise - Reports.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>All blank: no reporting server. With a direct connection URI is blank; with a Middle Tier only URI is set.</summary>
	public class ReportingServerPrefs {
		///<summary>Its key in PrefEdits; not a preference.</summary>
		public const string KEY="ReportingServer";
		public string CompName="";
		public string DbName="";
		public string MySqlUser="";
		///<summary>As it is stored (Secrets.Encrypt). Never in a log or a message.</summary>
		public string MySqlPassHash="";
		public string URI="";
		public string SslCa="";

		public static ReportingServerPrefs GetStored() {
			Meth.NoCheckMiddleTierRole();
			return new ReportingServerPrefs {
				CompName=PrefC.GetStringSilent(PrefName.ReportingServerCompName),
				DbName=PrefC.GetStringSilent(PrefName.ReportingServerDbName),
				MySqlUser=PrefC.GetStringSilent(PrefName.ReportingServerMySqlUser),
				MySqlPassHash=PrefC.GetStringSilent(PrefName.ReportingServerMySqlPassHash),
				URI=PrefC.GetStringSilent(PrefName.ReportingServerURI),
				SslCa=PrefC.GetStringSilent(PrefName.ReportingServerSslCa),
			};
		}

		///<summary>Writes those that changed. True when there was one.</summary>
		public bool Save() {
			bool isChanged=false;
			isChanged|=Prefs.UpdateString(PrefName.ReportingServerCompName,CompName);
			isChanged|=Prefs.UpdateString(PrefName.ReportingServerDbName,DbName);
			isChanged|=Prefs.UpdateString(PrefName.ReportingServerMySqlUser,MySqlUser);
			isChanged|=Prefs.UpdateString(PrefName.ReportingServerMySqlPassHash,MySqlPassHash);
			isChanged|=Prefs.UpdateString(PrefName.ReportingServerURI,URI);
			isChanged|=Prefs.UpdateString(PrefName.ReportingServerSslCa,SslCa);
			return isChanged;
		}

		///<summary>All of it as one text, only to compare.</summary>
		public string ToText() {
			return string.Join("\n",CompName,DbName,MySqlUser,MySqlPassHash,URI,SslCa);
		}

		///<summary>The security log's lines, one for each value that changed; a password without its value. Blank when nothing did.</summary>
		public static string GetLogText(ReportingServerPrefs prefsOld,ReportingServerPrefs prefsNew) {
			Meth.NoCheckMiddleTierRole();
			List<string> listLines=new List<string>();
			AddLine(listLines,"Server Name",prefsOld.CompName,prefsNew.CompName);
			AddLine(listLines,"Database",prefsOld.DbName,prefsNew.DbName);
			AddLine(listLines,"MySQL User",prefsOld.MySqlUser,prefsNew.MySqlUser);
			if(prefsOld.MySqlPassHash!=prefsNew.MySqlPassHash) {
				listLines.Add("MySQL Password changed");
			}
			AddLine(listLines,"URI",prefsOld.URI,prefsNew.URI);
			if(prefsOld.SslCa!=prefsNew.SslCa) {
				listLines.Add("SSL CA certificate changed");
			}
			return string.Join("\n",listLines);
		}

		private static void AddLine(List<string> listLines,string name,string valueOld,string valueNew) {
			if(valueOld!=valueNew) {
				listLines.Add(name+" changed from "+valueOld+" to "+valueNew);
			}
		}
	}
}
