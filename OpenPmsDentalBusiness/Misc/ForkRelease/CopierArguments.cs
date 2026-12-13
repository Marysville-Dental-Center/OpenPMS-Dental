// The command line between the program and UpdateFileCopier during a pull (UPDATE-CHECK, docs/specs/update-check.md section 3): the program
// builds it as a list (ToList, ForkReleases.GetFileCopierArguments) and the copier reads it back with Parse, strictly. This file has no
// dependencies outside .NET and CodeBase's ProgramNames because UpdateFileCopier compiles it too (linked), as it does ReleaseManifest.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>What UpdateFileCopier is told: the folder of the verified download, the program's process id, the program folder, whether to stop
	///the processes that run from the program folder and whether to start the program again, and with a direct connection the server, database
	///and user to start it with (the password hash only for a server on this computer). Five arguments, or nine with the connection.</summary>
	public sealed class CopierArguments {
		///<summary>The longest folder path accepted (the Windows long-path limit).</summary>
		public const int MAX_PATH_LENGTH=32767;
		///<summary>The longest server, database or user name accepted.</summary>
		public const int MAX_NAME_LENGTH=255;
		///<summary>The longest password hash accepted.</summary>
		public const int MAX_HASH_LENGTH=4096;

		///<summary>The folder that holds the verified download and its release manifest.</summary>
		public string FolderSource="";
		///<summary>The process id of the program that started the copier. Read and checked, not used to stop anything.</summary>
		public int ProcessId;
		///<summary>The program folder the files are copied into.</summary>
		public string FolderDest="";
		///<summary>Stop every process that runs from FolderDest before copying (UpdateFileCopier's KillProcessesInFolder).</summary>
		public bool DoKillProcesses;
		///<summary>Start the program from FolderDest when the copy is done.</summary>
		public bool DoLaunchProgram;
		///<summary>The database server to start the program with. Empty for the five-argument form.</summary>
		public string ServerName="";
		public string DatabaseName="";
		public string MySqlUser="";
		///<summary>The password hash, only for a server on this computer; empty otherwise.</summary>
		public string MySqlPassHash="";
		///<summary>True when Parse read the line of releases 0.1 to 0.3.1, which ended the program folder in \" and so joined the arguments after it
		///into the third one (docs/specs/update-check.md section 2.1).</summary>
		public bool IsLegacyLineRepaired;

		///<summary>The arguments in their order: five, or nine when ServerName is set.</summary>
		public List<string> ToList() {
			List<string> listArgs=new List<string>() {
				FolderSource,
				ProcessId.ToString(CultureInfo.InvariantCulture),
				FolderDest,
				DoKillProcesses?"True":"False",
				DoLaunchProgram?"True":"False",
			};
			if(!string.IsNullOrEmpty(ServerName)) {
				listArgs.Add(ServerName);
				listArgs.Add(DatabaseName);
				listArgs.Add(MySqlUser);
				listArgs.Add(MySqlPassHash);
			}
			return listArgs;
		}

		///<summary>Reads the copier's arguments, as Windows split its command line. Accepts the five and nine argument forms, and the three
		///arguments that the line of releases 0.1 to 0.3.1 becomes (IsLegacyLineRepaired). Anything else returns null with the reason in error:
		///another count, a folder that is not a full local or UNC path, a process id or a flag that does not read, a value with a double quote or
		///a control character, or one that is too long. Reads no file; GetFolderProblem checks the folders.</summary>
		public static CopierArguments? Parse(string[] arrayArgs,out string error) {
			error="";
			if(arrayArgs==null) {
				error="The update file copier was started without arguments.";
				return null;
			}
			CopierArguments copierArguments=new CopierArguments();
			List<string> listArgs;
			if(arrayArgs.Length==5 || arrayArgs.Length==9) {
				listArgs=arrayArgs.ToList();
			}
			else if(arrayArgs.Length==3) {
				List<string>? listRepaired=RepairLegacyLine(arrayArgs);
				if(listRepaired==null) {
					error="The update file copier was started with 3 arguments that are not the line of an earlier release.";
					return null;
				}
				listArgs=listRepaired;
				copierArguments.IsLegacyLineRepaired=true;
			}
			else {
				error="The update file copier was started with "+arrayArgs.Length.ToString(CultureInfo.InvariantCulture)
					+" arguments; it takes 5 or 9.";
				return null;
			}
			for(int i=0;i<listArgs.Count;i++) {
				string value=listArgs[i]??"";
				int maxLength=i==0 || i==2 ? MAX_PATH_LENGTH : (i==8 ? MAX_HASH_LENGTH : MAX_NAME_LENGTH);
				if(value.Length>maxLength) {
					error="Argument "+(i+1).ToString(CultureInfo.InvariantCulture)+" of the update file copier is too long.";
					return null;
				}
				if(value.Any(x => x=='"' || char.IsControl(x))) {
					error="Argument "+(i+1).ToString(CultureInfo.InvariantCulture)+" of the update file copier has a character it does not accept.";
					return null;
				}
			}
			string? folderSource=NormalizeFolder(listArgs[0]);
			string? folderDest=NormalizeFolder(listArgs[2]);
			if(folderSource==null || folderDest==null) {
				error="The update file copier takes full folder paths: "+(folderSource==null?listArgs[0]:listArgs[2]);
				return null;
			}
			if(string.Equals(folderSource,folderDest,StringComparison.OrdinalIgnoreCase)) {
				error="The update file copier was told to copy a folder into itself: "+folderSource;
				return null;
			}
			if(!int.TryParse(listArgs[1],NumberStyles.None,CultureInfo.InvariantCulture,out int processId)) {
				error="The process id the update file copier was given does not read: "+listArgs[1];
				return null;
			}
			if(!bool.TryParse(listArgs[3],out bool doKillProcesses) || !bool.TryParse(listArgs[4],out bool doLaunchProgram)) {
				error="The update file copier takes True or False for arguments 4 and 5: "+listArgs[3]+", "+listArgs[4];
				return null;
			}
			copierArguments.FolderSource=folderSource;
			copierArguments.ProcessId=processId;
			copierArguments.FolderDest=folderDest;
			copierArguments.DoKillProcesses=doKillProcesses;
			copierArguments.DoLaunchProgram=doLaunchProgram;
			if(listArgs.Count==9) {
				if(listArgs[5]=="") {
					error="The update file copier was given a connection without a server name.";
					return null;
				}
				copierArguments.ServerName=listArgs[5];
				copierArguments.DatabaseName=listArgs[6];
				copierArguments.MySqlUser=listArgs[7];
				copierArguments.MySqlPassHash=listArgs[8];
			}
			return copierArguments;
		}

		///<summary>The arguments of the line releases 0.1 to 0.3.1 built, split by Windows, back in their five or nine places, or null when the three
		///arguments are not that line. Those releases quoted the program folder, which ends in a backslash on .NET, as "C:\folder\": the \" is a
		///literal quote, so the folder, the flags and the connection values arrive as one third argument, folder"True True server database user
		///hash, the hash followed by a lone quote when it is empty. None of those values had a space or a quote in that line.</summary>
		private static List<string>? RepairLegacyLine(string[] arrayArgs) {
			string joined=arrayArgs[2]??"";
			int indexQuote=joined.IndexOf('"');
			if(indexQuote<=0) {
				return null;
			}
			string folder=joined.Substring(0,indexQuote);
			string rest=joined.Substring(indexQuote+1);
			bool isHashEmpty=false;
			if(rest.EndsWith("\"",StringComparison.Ordinal)) {
				rest=rest.Substring(0,rest.Length-1);
				isHashEmpty=true;
			}
			if(rest.Contains('"') || rest.Any(x => char.IsControl(x))) {
				return null;
			}
			string[] arrayTokens=rest.Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries);
			List<string> listArgs=new List<string>() { arrayArgs[0]??"",arrayArgs[1]??"",folder };
			if(arrayTokens.Length==2 && !isHashEmpty) {
				listArgs.AddRange(arrayTokens);
				return listArgs;
			}
			if(arrayTokens.Length==5 && isHashEmpty) {
				listArgs.AddRange(arrayTokens);
				listArgs.Add("");
				return listArgs;
			}
			if(arrayTokens.Length==6 && !isHashEmpty) {
				listArgs.AddRange(arrayTokens);
				return listArgs;
			}
			return null;
		}

		///<summary>The folder as a full path without a trailing separator (a drive root keeps its own), or null when it is not a fully qualified
		///local or UNC path.</summary>
		private static string? NormalizeFolder(string folder) {
			if(string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder)) {
				return null;
			}
			string folderFull;
			try {
				folderFull=Path.GetFullPath(folder);
			}
			catch(ArgumentException) {
				return null;
			}
			catch(NotSupportedException) {
				return null;
			}
			catch(PathTooLongException) {
				return null;
			}
			return Path.TrimEndingDirectorySeparator(folderFull);//Keeps a root's own separator.
		}

		///<summary>"" when the folders are what a pull leaves: the source folder holds the release manifest (ReleaseManifest.FILE_NAME) and the
		///destination is a program folder (it holds the program, programExeFileName). Otherwise the reason; nothing may then be stopped or copied.
		///</summary>
		public string GetFolderProblem(string programExeFileName) {
			if(!Directory.Exists(FolderSource)) {
				return "The folder of the update is not there: "+FolderSource;
			}
			if(!File.Exists(Path.Combine(FolderSource,ReleaseManifest.FILE_NAME))) {
				return "The folder of the update holds no release manifest ("+ReleaseManifest.FILE_NAME+"): "+FolderSource;
			}
			if(!Directory.Exists(FolderDest)) {
				return "The program folder is not there: "+FolderDest;
			}
			if(!File.Exists(Path.Combine(FolderDest,programExeFileName))) {
				return "The folder to update is not a program folder (it has no "+programExeFileName+"): "+FolderDest;
			}
			return "";
		}
	}
}
