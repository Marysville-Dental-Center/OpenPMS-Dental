// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 2): the practice's folder for copies of the crash reports: the setting, and what is checked before it is saved.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	///<summary>What a check of the folder found: the folder as it is to be saved, why it can't be, and what the user is asked first.</summary>
	public sealed class CrashFolderCheck {
		public string Folder { get; }
		///<summary>"" when it can be saved.</summary>
		public string Problem { get; }
		public IReadOnlyList<string> Questions { get; }

		public CrashFolderCheck(string folder,string problem,params string[] arrayQuestions) {
			Folder=folder;
			Problem=problem;
			Questions=arrayQuestions;
		}
	}

	public static class CrashFolder {
		///<summary>The key in forksetting. Blank or no row: no copies.</summary>
		public const string KEY="CrashReportFolder";
		private const string CODE_UNKNOWN="unknown_setting";
		private const int ERROR_MORE_DATA=234;
		private static readonly string[] _arrayProgramExtensions=new[] { ".exe",".com",".bat",".cmd",".ps1",".vbs",".js",".msi",".lnk",".url",".scr" };

		///<summary>For tests: how long the folder may take to answer.</summary>
		internal static TimeSpan TimeLimit { get; set; }=TimeSpan.FromSeconds(15);

		///<summary>For tests: asks the folder instead of GetFolderProblem.</summary>
		internal static Func<string,string>? FuncGetFolderProblemOverride { get; set; }

		///<summary>Null when it could not be read: then nobody knows what is stored.</summary>
		public static string? GetStored() {
			return ForkSettings.IsValueKnown(KEY) && ForkSettings.TryGetCached(KEY,out string? value) ? (value??"").Trim() : null;
		}

		///<summary>The settings were read: this computer keeps the folder, for a crash before the next sign-in, and copies what waits.</summary>
		public static void Learn() {
			string? folder=GetStored();
			if(folder!=null) {
				CrashReportCopies.Learn(folder);
			}
		}

		///<summary>Saves it by itself, for whoever has the Setup permission. "" when it is saved, else why not, for the user.</summary>
		public static string Save(string folder) {
			try {
				ForkSettings.Save(new List<ForkSetting> { new ForkSetting { SettingKey=KEY,SettingValue=folder } },EnumPermType.Setup,"");
				CrashReportCopies.Learn(folder);
				return "";
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ApiException) {
				ApiException? apiException=ex as ApiException??ex.InnerException as ApiException;
				if(apiException!=null && (apiException.Code==CODE_UNKNOWN || apiException.FieldErrors.Any(x => x.Code==CODE_UNKNOWN))) {
					return Lans.g("CrashFolder","The OpenPMS API on your server doesn't know this setting yet. It can be set after the server's next update.");
				}
				return ex.Message;
			}
		}

		///<summary>CrashReportMask.FuncDescribe: the words that the program makes itself, from numbers, codes and the names of its methods. The database's messages quote values, so of those the number.</summary>
		public static string? Describe(Exception exception) {
			switch(exception) {
				case ApiException apiException:
					return apiException.ToLogLine();
				case DataConnectionBase.NoDatabaseException noDatabaseException:
					return noDatabaseException.Message;
				case MySqlConnector.MySqlException mySqlException:
					return "Database error "+mySqlException.Number.ToString(CultureInfo.InvariantCulture);
				default:
					return null;
			}
		}

		///<summary>Asks the folder in the background, for at most TimeLimit: one that doesn't answer keeps nobody waiting longer.</summary>
		public static async Task<CrashFolderCheck> CheckAsync(string text) {
			CrashFolderCheck check=CheckText(text,GetNetworkPath,IsOfThisComputer);
			if(check.Problem!="" || check.Folder=="") {
				return check;
			}
			Func<string,string> funcGetProblem=FuncGetFolderProblemOverride??GetFolderProblem;
			Task<string> taskProblem=System.Threading.Tasks.Task.Run(() => funcGetProblem(check.Folder));
			if(await System.Threading.Tasks.Task.WhenAny(taskProblem,System.Threading.Tasks.Task.Delay(TimeLimit)).ConfigureAwait(false)!=taskProblem) {
				return new CrashFolderCheck(check.Folder,Lans.g("CrashFolder","The folder does not answer. Check that its computer is on, or try again later."));
			}
			string problem=await taskProblem.ConfigureAwait(false);
			return problem=="" ? check : new CrashFolderCheck(check.Folder,problem);
		}

		///<summary>What can be said without asking the folder. funcGetNetworkPath: what a drive letter stands for, null when it is no network drive, "" when Windows doesn't say. funcIsOfThisComputer:
		///whether the drive is one of this computer.</summary>
		internal static CrashFolderCheck CheckText(string text,Func<char,string?> funcGetNetworkPath,Func<char,bool> funcIsOfThisComputer) {
			string folder=(text??"").Trim().Trim('"').Trim();
			if(folder=="") {
				return new CrashFolderCheck("","");
			}
			CrashFolderCheck Refuse(string problem) {
				return new CrashFolderCheck(folder,problem);
			}
			string example=" \\\\server\\share\\folder";
			if(folder.Contains("://",StringComparison.Ordinal) || folder.StartsWith("www.",StringComparison.OrdinalIgnoreCase)
				|| folder.Contains("\\DavWWWRoot",StringComparison.OrdinalIgnoreCase) || (folder.StartsWith("\\\\",StringComparison.Ordinal) && folder.Split('\\')[2].Contains('@')))
			{
				return Refuse(Lans.g("CrashFolder","A web address can't be used. Enter a folder on the network, such as")+example);
			}
			folder=folder.Replace('/','\\');
			if(folder.StartsWith("\\\\?\\",StringComparison.Ordinal) || folder.StartsWith("\\\\.\\",StringComparison.Ordinal)
				|| folder.Any(x => char.IsControl(x) || "<>\"|?*".Contains(x)) || folder.LastIndexOf(':')>1)
			{
				return Refuse(Lans.g("CrashFolder","This is not the path of a folder."));
			}
			bool isDrive=folder.Length>=3 && folder[0]<128 && char.IsLetter(folder[0]) && folder[1]==':' && folder[2]=='\\';
			string[] arrayParts=folder.Split('\\');
			bool isNetwork=folder.StartsWith("\\\\",StringComparison.Ordinal) && arrayParts.Length>=4 && arrayParts[2]!="" && arrayParts[3]!="";
			if(!isDrive && !isNetwork) {
				return Refuse(Lans.g("CrashFolder","Enter the whole path of the folder, such as")+example);
			}
			if(_arrayProgramExtensions.Contains(Path.GetExtension(folder.TrimEnd('\\')),StringComparer.OrdinalIgnoreCase)) {
				return Refuse(Lans.g("CrashFolder","This is a program or a file. Enter a folder."));
			}
			List<string> listQuestions=new List<string>();
			if(isDrive) {
				string? networkPath=funcGetNetworkPath(folder[0]);
				if(networkPath=="") {
					return Refuse(Lans.g("CrashFolder","Windows doesn't say which network folder this drive letter stands for, and another computer may use the letter for something else. Enter the network path, such as")
						+example);
				}
				if(networkPath!=null) {
					folder=networkPath.TrimEnd('\\')+folder.Substring(2);
				}
				else if(funcIsOfThisComputer(folder[0])) {
					listQuestions.Add(Lans.g("CrashFolder","This folder is on a drive of this computer. Every other computer would look for it on its own drive. Use it all the same?"));
				}
				else {
					return Refuse(Lans.g("CrashFolder","There is no such drive on this computer."));
				}
			}
			folder=Path.GetFullPath(folder);
			if(folder!=Path.GetPathRoot(folder) || !isDrive) {
				folder=folder.Length>3 ? folder.TrimEnd('\\') : folder;
			}
			string[] arrayFolders=folder.Split('\\');
			int index=Array.FindIndex(arrayFolders,x => x.Equals("Users",StringComparison.OrdinalIgnoreCase) || x.Equals("Documents and Settings",StringComparison.OrdinalIgnoreCase));
			if(index>=0 && index<arrayFolders.Length-1 && !arrayFolders[index+1].Equals("Public",StringComparison.OrdinalIgnoreCase)) {
				listQuestions.Add(Lans.g("CrashFolder","This folder seems to be in the Windows profile of one user. Others may not be able to write there, and it goes with that user. Use it all the same?"));
			}
			return new CrashFolderCheck(folder,"",listQuestions.ToArray());
		}

		///<summary>Whether the folder is there and this user may make a file in it. That is all a copy needs, so nothing is listed.</summary>
		internal static string GetFolderProblem(string folder) {
			if(File.Exists(folder)) {
				return Lans.g("CrashFolder","This is a program or a file. Enter a folder.");
			}
			string path=Path.Combine(folder,"openpms-check-"+Guid.NewGuid().ToString("N")+".txt");
			try {
				//Windows deletes it as it is closed.
				using FileStream fileStream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose);
				fileStream.Write(Encoding.ASCII.GetBytes("Open PMS - Dental looked whether crash reports can be written here."));
				return "";
			}
			catch(DirectoryNotFoundException) {
				return Lans.g("CrashFolder","The folder doesn't exist. Make it first, then enter it here.");
			}
			catch(UnauthorizedAccessException) {
				return Lans.g("CrashFolder","You may not make a file in this folder. Every user of Open PMS needs the right to create files there.");
			}
			catch(IOException ex) {
				return Lans.g("CrashFolder","The folder can't be reached or takes no file.")+" (0x"+ex.HResult.ToString("X8",CultureInfo.InvariantCulture)+")";
			}
		}

		private static bool IsOfThisComputer(char drive) {
			DriveType driveType=new DriveInfo(drive.ToString()).DriveType;
			return driveType==DriveType.Fixed || driveType==DriveType.Removable || driveType==DriveType.Ram;
		}

		///<summary>Null for a drive that is none of the network.</summary>
		private static string? GetNetworkPath(char drive) {
			if(new DriveInfo(drive.ToString()).DriveType!=DriveType.Network) {
				return null;
			}
			int length=1024;
			StringBuilder stringBuilder=new StringBuilder(length);
			int result=WNetGetConnection(drive+":",stringBuilder,ref length);
			if(result==ERROR_MORE_DATA) {
				stringBuilder=new StringBuilder(length);
				result=WNetGetConnection(drive+":",stringBuilder,ref length);
			}
			string path=result==0 ? stringBuilder.ToString() : "";
			return path.StartsWith("\\\\",StringComparison.Ordinal) ? path : "";
		}

		[DllImport("mpr.dll",CharSet=CharSet.Unicode)]
		private static extern int WNetGetConnection(string localName,StringBuilder remoteName,ref int length);
	}
}
