// PUBLIC-INSTALL (docs/specs/public-install.md, section 1): may this version take the place of the one that is installed in a folder? Setup asks it (/replaces=) before it changes a file.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Text.RegularExpressions;
using CodeBase;
using DataConnectionBase;

namespace OpenPmsDentalDbSettings {
	///<summary>A version before 1.0 works with the practice's own database. From 1.0 on the program works only through an OpenPMS API server, and that server changes the database so that a version before no longer
	///opens it. So this version replaces such a one only when the practice's server is named, answers, knows this computer and has brought the practice's database to this version. Nothing on the computer is changed.
	///</summary>
	public static class ReplaceCheck {
		private static readonly Version _versionFirstWithoutDatabase=new Version(1,0);
		private const string URL_RELEASES="https://github.com/Marysville-Dental-Center/OpenPMS-Dental/releases";
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(30);
		///<summary>The tests only: the certificate for a thumbprint, in place of the computer's store. Null in the tool.</summary>
		internal static Func<string,X509Certificate2> FuncFindCertificateForTests;
		///<summary>The tests only: the release installed in the folder. Null in the tool.</summary>
		internal static Func<string,string> FuncGetInstalledForTests;

		///<summary>0.5.3 of "0.5.3" or "0.5.3+abc"; null for anything else.</summary>
		public static Version ParseRelease(string text) {
			Match match=Regex.Match(text??"",@"^\s*(\d{1,5}(\.\d{1,5}){1,3})(\s|\+|$)",RegexOptions.CultureInvariant);
			return match.Success ? Version.Parse(match.Groups[1].Value) : null;
		}

		///<summary>The release in the program folder, as the program itself says it: Windows' list of programs names the last one that came by a setup, not the one that came by an update. Null: no program is there.
		///</summary>
		private static string GetInstalled(string folder) {
			if(FuncGetInstalledForTests!=null) {
				return FuncGetInstalledForTests(folder);
			}
			string path=Path.Combine(folder,ProgramNames.ExeFileName);
			return File.Exists(path) ? (FileVersionInfo.GetVersionInfo(path).ProductVersion??"").Trim() : null;
		}

		private static string GetOwnRelease() {
			return (typeof(ReplaceCheck).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion??"").Split('+')[0];
		}

		///<summary>Exit code 0, or EXIT_NOT_REPLACED with what the person reads. funcAskPassword (with /prompt): the password of the certificate file with this name.</summary>
		public static DbSettingsResult Run(DbSettingsArgs dbSettingsArgs,Func<string,string> funcAskPassword) {
			string installed=GetInstalled(dbSettingsArgs.FolderReplaced);
			if(installed==null) {
				return new DbSettingsResult(DbSettingsRunner.EXIT_OK,"No version is installed in this folder.");
			}
			Version versionInstalled=ParseRelease(installed);
			if(versionInstalled!=null && versionInstalled>=_versionFirstWithoutDatabase) {//a repair, or an update by hand: the server may be away
				return new DbSettingsResult(DbSettingsRunner.EXIT_OK,"Version "+installed+" is installed here, which works through the OpenPMS API too.");
			}
			string problem;
			try {
				problem=GetProblem(dbSettingsArgs,versionInstalled,funcAskPassword);
			}
			catch(DbSettingsException ex) {
				problem=ex.Message;
			}
			if(problem=="") {
				return new DbSettingsResult(DbSettingsRunner.EXIT_OK,"The practice's server is ready for this version.");
			}
			return new DbSettingsResult(DbSettingsRunner.EXIT_NOT_REPLACED,"Nothing was changed on this computer.\r\n\r\n"
				+"Open PMS "+(installed=="" ? "of an unknown version" : installed)+" is installed here, and it works with the practice's own database. Version "+GetOwnRelease()+" works only through an OpenPMS API server that serves "
				+"this practice. "+problem+"\r\n\r\n"
				+"Stay with version 0.5: it goes on working as before, and it has updates of its own: "+URL_RELEASES+"\r\n\r\n"
				+"Version "+GetOwnRelease()+" is for a practice that begins with it, or whose server was set up for the change.");
		}

		private static string GetProblem(DbSettingsArgs dbSettingsArgs,Version versionInstalled,Func<string,string> funcAskPassword) {
			//What the installed version's settings name counts where nothing else is given.
			string configPath=DbConnectionConfig.GetConfigPath(dbSettingsArgs.FolderReplaced);
			DbConnectionConfig dbConnectionConfig=DbSettingsRunner.ReadCurrent(configPath);
			string address=string.IsNullOrEmpty(dbSettingsArgs.ApiAddress) ? DbSettingsApi.ReadAddress(configPath,out _) : dbSettingsArgs.ApiAddress;
			if(address=="") {
				return "No server is named, neither in the settings of this computer nor here.";
			}
			X509Certificate2Collection x509Certificate2CollectionCa=ApiTls.LoadOfficeCa(dbSettingsArgs.CaFile??(dbSettingsArgs.IsCaGroupPolicy ? "" : dbConnectionConfig.SslCa),out string problem);
			if(x509Certificate2CollectionCa==null) {
				return problem;
			}
			using(X509Certificate2 x509Certificate2=GetCertificate(dbSettingsArgs,dbConnectionConfig,funcAskPassword,out problem)) {
				if(x509Certificate2==null) {
					return problem;
				}
				ApiConnectionTestResult apiConnectionTestResult=ApiConnectionTest.AskProgramStatus(address,x509Certificate2,x509Certificate2CollectionCa,TimeProvider.System,_timeout);
				return apiConnectionTestResult.IsOk ? Judge(address,apiConnectionTestResult.ProgramStatus,versionInstalled,dbSettingsArgs.LevelNeeded) : apiConnectionTestResult.GetText();
			}
		}

		private static X509Certificate2 GetCertificate(DbSettingsArgs dbSettingsArgs,DbConnectionConfig dbConnectionConfig,Func<string,string> funcAskPassword,out string problem) {
			problem="";
			if(dbSettingsArgs.PfxFile!=null) {
				string password=dbSettingsArgs.SecretsFile==null ? null : DbSettingsSecrets.ReadFile(dbSettingsArgs.SecretsFile).PfxPassword;
				if(password==null && dbSettingsArgs.IsPrompt) {
					password=funcAskPassword(Path.GetFileName(dbSettingsArgs.PfxFile));
				}
				return ClientCertificateStore.LoadPfxForAsking(dbSettingsArgs.PfxFile,password??"");
			}
			string thumbprint=dbSettingsArgs.Thumbprint??dbConnectionConfig.ClientCertThumbprint;
			if(string.IsNullOrEmpty(thumbprint)) {
				problem="This computer has no certificate yet, by which the server would know it.";
				return null;
			}
			return FuncFindCertificateForTests==null ? ApiTls.FindClientCertificate(thumbprint,out problem) : FuncFindCertificateForTests(thumbprint);
		}

		private static string Judge(string address,ApiProgramStatusSaid apiProgramStatusSaid,Version versionInstalled,string levelNeeded) {
			if(apiProgramStatusSaid.UpdateComputerName!="" || apiProgramStatusSaid.IsUpdateFailed) {
				return "An update of the practice's database is running, or was broken off. Try again when it has ended.";
			}
			if(apiProgramStatusSaid.SchemaLevel.Length!=10 || string.CompareOrdinal(apiProgramStatusSaid.SchemaLevel,levelNeeded)<0) {
				return "The server at "+address+" has not brought the practice's database to this version yet. The server is updated first, then the computers.";
			}
			//The practice's database knows each release that was published in it. One that never heard of a release as new as the one installed here is another practice's, or a new and empty one.
			Version versionPublished=ParseRelease(apiProgramStatusSaid.ReleaseVersion);
			if(versionPublished==null || (versionInstalled!=null && versionPublished<versionInstalled)) {
				return "The server at "+address+" does not have the database that this computer works with: it knows no release as new as the one installed here.";
			}
			return "";
		}
	}
}
