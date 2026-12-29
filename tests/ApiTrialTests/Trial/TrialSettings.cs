// Where the trial's service and its two databases are: the settings file that the service's kit writes (docs/specs/api-trial.md, sections 2 and 11).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	///<summary>The kit's trial-info.txt, one Name=value a line. It has made-up passwords: nothing here puts a value of it into a message but addresses, names and marks.</summary>
	public sealed class TrialSettings {
		///<summary>The settings file. Not set: the trial against the service does not run.</summary>
		public const string VARIABLE_FILE="OPMS_API_TRIAL";
		///<summary>The command that puts the kit back to its start, run by cmd.exe; it returns 0 when the service answers again.</summary>
		public const string VARIABLE_RESET="OPMS_API_TRIAL_RESET";
		///<summary>The commit of the service, which names its KnownFaults/(commit).tsv.</summary>
		public const string VARIABLE_SERVICE="OPMS_API_TRIAL_SERVICE";
		private readonly Dictionary<string,string> _dictValues=new Dictionary<string,string>(StringComparer.Ordinal);
		private readonly string _fileName;
		public ApiAddress Address { get; }
		///<summary>The program's own way.</summary>
		public TrialDatabaseAddress DatabaseDirect { get; }
		///<summary>The one the service is on.</summary>
		public TrialDatabaseAddress DatabaseRouted { get; }
		///<summary>The image folder of the program's own way, and the one the service has.</summary>
		public string FolderImagesDirect => Get("ImagesDirect");
		public string FolderImagesRouted => Get("Images");
		///<summary>Null for a kit without the stand-in for the mail server.</summary>
		public TrialMail? Mail { get; }
		public string PathCertificateAuthority => Get("CertificateAuthority");
		public string PathClientCertificate => Get("ClientCertificate");
		public string PasswordClientCertificate => Get("ClientCertificatePassword");

		///<summary>Null when the variable is not set.</summary>
		public static TrialSettings? ReadFromVariable() {
			string? path=Environment.GetEnvironmentVariable(VARIABLE_FILE);
			return string.IsNullOrEmpty(path) ? null : ReadFile(path!);
		}

		public static TrialSettings ReadFile(string path) {
			return new TrialSettings(Path.GetFileName(path),File.ReadAllLines(path));
		}

		public TrialSettings(string fileName,IEnumerable<string> lines) {
			_fileName=fileName;
			foreach(string line in lines.Where(x => x!="" && x[0]!='#')) {
				int index=line.IndexOf('=');
				if(index<1) {
					throw new TrialRefusedException(_fileName+" has a line that is no Name=value.");
				}
				_dictValues[line.Substring(0,index).Trim()]=line.Substring(index+1).Trim();
			}
			Address=ApiAddress.TryParse(Get("ApiAddress"),out string problem)??throw new TrialRefusedException("ApiAddress of "+_fileName+": "+problem);
			TrialGuard.CheckAddress(Address.Host);
			Mail=TrialMail.Read(name => _dictValues.TryGetValue(name,out string? value) ? value : "");
			DatabaseDirect=GetDatabase("DatabaseDirect");
			DatabaseRouted=GetDatabase("DatabaseRouted");
		}

		private TrialDatabaseAddress GetDatabase(string name) {
			string server=Get("DatabaseServer");
			int index=server.LastIndexOf(':');
			if(index<1 || !int.TryParse(server.Substring(index+1),NumberStyles.None,CultureInfo.InvariantCulture,out int port)) {
				throw new TrialRefusedException("DatabaseServer of "+_fileName+" is no server:port.");
			}
			return new TrialDatabaseAddress { Host=server.Substring(0,index),Port=port,Name=Get(name),User=Get("DatabaseUser"),Password=GetNamed("DatabasePassword"),Mark=Get(name+"Mark"),
				MailHost=Mail==null ? "" : TrialMail.HOST };
		}

		///<summary>May be empty, but the file has to say so: the MariaDB of the tests has no password.</summary>
		private string GetNamed(string name) {
			return _dictValues.TryGetValue(name,out string? value) ? value : throw new TrialRefusedException(_fileName+" does not say "+name+".");
		}

		private string Get(string name) {
			return _dictValues.TryGetValue(name,out string? value) && value!="" ? value : throw new TrialRefusedException(_fileName+" does not say "+name+".");
		}
	}
}
