// The path of a file an image's row names: a document's, an EOB's, an amendment's, their thumbnails', and the folder a patient's row names. Every read,
// export, copy, move and delete of these files gets its path here, for a folder and for cloud storage alike, so the stored name is checked before the file
// is used (docs/port-notes/IMG-NAMES.md). Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;

namespace OpenPmsDentalBusiness {
	///<summary>TryGet... answers null when there is no name or it is not used; Get... throws an ODException a person can read when it is not used, and joins a blank name
	///to the folder, which is no file. A name that is not used gets one line in the log, with the number of the record and never the name.</summary>
	public static class StoredFiles {
		private const string LOG_FOLDER="StoredFiles";

		///<summary>What a person reads when a file is not opened, exported, copied or saved because of its stored name.</summary>
		public static string TextNotUsed {
			get { return Lans.g("ImageStore","The file cannot be opened: the name stored for it is not the name of a file."); }
		}

		public static string TextFolderNotUsed {
			get { return Lans.g("ImageStore","The patient's image folder cannot be opened: the name stored for it is not the name of a folder."); }
		}

		#region Documents
		public static string? TryGetPath(string? patFolder,Document document) {
			return TryGetPath(patFolder,document.FileName,GetRecord(document));
		}

		public static string GetPath(string? patFolder,Document document) {
			return GetPath(patFolder,document.FileName,GetRecord(document));
		}

		///<summary>Thumbnails\[the document's file name] in the patient's folder.</summary>
		public static string? TryGetThumbnailPath(string? patFolder,Document document) {
			if(string.IsNullOrWhiteSpace(patFolder)) {
				return null;
			}
			return TryGetPath(ODFileUtils.CombinePaths(patFolder,"Thumbnails"),document);
		}

		private static string GetRecord(Document document) {
			return "DocNum "+document.DocNum.ToString();
		}
		#endregion Documents

		#region EOBs, amendments and claim attachments
		public static string? TryGetPath(string? eobFolder,EobAttach eobAttach) {
			return TryGetPath(eobFolder,eobAttach.FileName,GetRecord(eobAttach));
		}

		public static string GetPath(string? eobFolder,EobAttach eobAttach) {
			return GetPath(eobFolder,eobAttach.FileName,GetRecord(eobAttach));
		}

		private static string GetRecord(EobAttach eobAttach) {
			return "EobAttachNum "+eobAttach.EobAttachNum.ToString();
		}

		public static string? TryGetPath(string? amdFolder,EhrAmendment ehrAmendment) {
			return TryGetPath(amdFolder,ehrAmendment.FileName,GetRecord(ehrAmendment));
		}

		public static string GetPath(string? amdFolder,EhrAmendment ehrAmendment) {
			return GetPath(amdFolder,ehrAmendment.FileName,GetRecord(ehrAmendment));
		}

		private static string GetRecord(EhrAmendment ehrAmendment) {
			return "EhrAmendmentNum "+ehrAmendment.EhrAmendmentNum.ToString();
		}

		///<summary>The image in the patient's folder that a sent claim attachment names.</summary>
		public static string? TryGetPath(string? patFolder,ClaimAttach claimAttach) {
			return TryGetPath(patFolder,claimAttach.ActualFileName,"ClaimAttachNum "+claimAttach.ClaimAttachNum.ToString());
		}
		#endregion EOBs, amendments and claim attachments

		#region The patient's folder
		///<summary>The image folder of a patient under the A to Z folder, by the name in the patient's row: [its first letter]\[the name].</summary>
		public static string? TryGetPatientFolder(string? atoZPath,string? imageFolder,long patNum) {
			if(string.IsNullOrEmpty(imageFolder)) {
				return null;
			}
			string folderLetter=imageFolder.Substring(0,1).ToUpper();
			//Without an A to Z folder the path is relative, as it always was; ImageStore.GetPatientFolder refuses that itself.
			string? path=string.IsNullOrEmpty(atoZPath)
				? (PathInside.IsFileName(imageFolder) ? ODFileUtils.CombinePaths(folderLetter,imageFolder) : null)
				: PathInside.GetFilePath(ODFileUtils.CombinePaths(atoZPath,folderLetter),imageFolder);
			if(path==null) {
				WriteLog("PatNum "+patNum.ToString()+", image folder",null);
			}
			return path;
		}

		public static string GetPatientFolder(string? atoZPath,Patient patient) {
			return TryGetPatientFolder(atoZPath,patient.ImageFolder,patient.PatNum)??throw new ODException(TextFolderNotUsed);
		}
		#endregion The patient's folder

		///<summary>For a caller that has the name alone. record is what the log says in place of the name, for example "DocNum 12". actionLog takes the log's line in a
		///test.</summary>
		public static string? TryGetPath(string? folder,string? fileName,string record,Action<string>? actionLog=null) {
			if(string.IsNullOrEmpty(fileName) || string.IsNullOrWhiteSpace(folder)) {
				return null;
			}
			string? path=PathInside.GetFilePath(folder,fileName);
			if(path==null) {
				WriteLog(record,actionLog);
			}
			return path;
		}

		private static string GetPath(string? folder,string? fileName,string record) {
			if(string.IsNullOrEmpty(fileName)) {
				return ODFileUtils.CombinePaths(folder,"");
			}
			if(string.IsNullOrWhiteSpace(folder) && PathInside.IsFileName(fileName)) {
				return fileName;//images in the database have no folder: the name alone, which nobody opens
			}
			return TryGetPath(folder,fileName,record)??throw new ODException(TextNotUsed);
		}

		private static void WriteLog(string record,Action<string>? actionLog) {
			string line=record+": the stored name is not used, it is not a name in its folder.";
			if(actionLog==null) {
				Logger.WriteLine(line,LOG_FOLDER);
				return;
			}
			actionLog(line);
		}
	}
}
