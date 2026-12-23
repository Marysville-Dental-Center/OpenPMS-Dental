// BUGS-PATIENTS (docs/specs/api-patients.md, section 9, bug 42): the files Paperless Technology writes with what a patient filled in. They are deleted only
// once everything in them is saved. When it is not, they are kept beside it under another name, and staff are told which: what the patient wrote is
// nowhere else.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental.Bridges {
	public static class PaperlessImportFiles {
		///<summary>What a file that was not imported is called: its name, NOT_IMPORTED and when. The bridge reads only its own names, so it is never read
		///again by itself.</summary>
		public const string NOT_IMPORTED="_not_imported_";

		///<summary>Runs funcImport, which reads the files and saves what they hold; false, after its own message, or an exception: not everything was saved. The files
		///are deleted after a full import, else kept (Keep) and named to staff through actionShow. Never throws: it runs on the file watcher's thread, where an
		///exception would end the program.</summary>
		public static void Import(string[] arrayPaths,Func<bool> funcImport,DateTime dateTimeNow,Action<string> actionShow) {
			string reason="";
			bool isImported=false;
			try {
				isImported=funcImport();
			}
			catch(Exception ex) {
				reason=ex is OpenPmsDentalBusiness.Api.ApiException || ex is ODException || ex is IOException ? ex.Message : "";//a database's message can quote values
				Logger.WriteLine("Paperless Technology import stopped: "+ex.GetType().Name,"PaperlessTechnology");
			}
			if(isImported) {
				foreach(string path in arrayPaths) {
					try {
						File.Delete(path);
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						Logger.WriteLine("Paperless Technology: an imported file could not be deleted: "+ex.GetType().Name,"PaperlessTechnology");
					}
				}
				return;
			}
			List<string> listKept=Keep(arrayPaths,dateTimeNow);
			actionShow(Lans.g("PaperlessTechnology","The PT Dental import was not finished. Look at the patient's chart for what is missing.")+(reason=="" ? "" : "\r\n"+reason)
				+(listKept.Count==0 ? "" : "\r\n\r\n"+Lans.g("PaperlessTechnology","What the patient filled in is kept in:")+"\r\n"+string.Join("\r\n",listKept)));
		}

		///<summary>Renames the files that exist, so that the next import does not overwrite them. Returns where each is now; one that cannot be renamed stays.</summary>
		public static List<string> Keep(string[] arrayPaths,DateTime dateTimeNow) {
			List<string> listKept=new List<string>();
			foreach(string path in arrayPaths.Where(x => File.Exists(x))) {
				string pathKept=Path.Combine(Path.GetDirectoryName(path)??"",Path.GetFileNameWithoutExtension(path)+NOT_IMPORTED
					+dateTimeNow.ToString("yyyyMMdd_HHmmss",CultureInfo.InvariantCulture)+Path.GetExtension(path));
				try {
					File.Move(path,pathKept);
					listKept.Add(pathKept);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					Logger.WriteLine("Paperless Technology: a file could not be renamed: "+ex.GetType().Name,"PaperlessTechnology");
					listKept.Add(path);
				}
			}
			return listKept;
		}
	}
}
