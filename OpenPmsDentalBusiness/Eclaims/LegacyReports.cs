// LEGACY-SEND, slice LS-5 (docs/specs/legacy-claims-sending.md, sections 3 and 6.7): the reports and ERAs that the program's own connections fetched into the report folder, at a practice whose claims the
// OpenPMS API keeps. The API imports each (importLegacyReport: what Etranss.ProcessIncomingReport wrote, an ERA's automatic posting included); the program writes none of it. A file leaves the folder
// only once its report is imported. The texts are patient data: the log gets file names' numbers and sizes only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class LegacyReports {
		public const string CodeUnreadable="report_unreadable";
		public const string TextNotRead="These files could not be opened. They are tried again next time:";
		public const string TextUnreadable="Failed to process following files due to malformed data:";
		public const string TextTooLarge="These files are too large to import:";
		public const string TextNotMoved="These files were imported, but could not be moved to the archive folder. Move them there yourself:";
		public const string TextLater="The OpenPMS API did not take the reports. They stay in the report folder and are imported next time:";

		///<summary>Imports the files, one after another, and moves each to the archive. funcIsCancelled is asked before each file, with its place. Stops at the first one that the API does not answer
		///about: the others would wait as long. Returns what staff should know; "" for nothing.</summary>
		public static string ImportFiles(ILegacySendApi legacySendApi,long hqClearinghouseNum,List<string> listPaths,string folderArchive,Func<int,bool>? funcIsCancelled=null) {
			List<string> listNotRead=new List<string>();
			List<string> listUnreadable=new List<string>();
			List<string> listTooLarge=new List<string>();
			List<string> listNotMoved=new List<string>();
			string textLater="";
			for(int i=0;i<listPaths.Count;i++) {
				if(ODCancellation.IsCancellationRequested || (funcIsCancelled!=null && funcIsCancelled(i))) {
					break;
				}
				string path=listPaths[i];
				string text;
				DateTime dateTimeCreated;
				try {
					if(new FileInfo(path).Length>ApiClaims.LegacyTextBytesMax) {
						listTooLarge.Add(path);
						continue;
					}
					dateTimeCreated=File.GetCreationTime(path);
					text=File.ReadAllText(path);
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {//its connection may still be writing it
					Log("a report file could not be read: "+ex.GetType().Name);
					listNotRead.Add(path);
					continue;
				}
				if(!string.IsNullOrWhiteSpace(text)) {//an empty file says nothing: it is archived as it is
					try {
						ImportLegacyReportResponse importLegacyReportResponse=legacySendApi.ImportReport(new ImportLegacyReportRequest { ClearinghouseNum=hqClearinghouseNum,MessageText=text,
							DateTimeReport=new DateTimeOffset(dateTimeCreated) },MakeKey(hqClearinghouseNum,dateTimeCreated,text));
						Log("a report ("+importLegacyReportResponse.Etype+") is imported"+(importLegacyReportResponse.AlreadyImported ? ", as it was before" : "")+": "
							+string.Join(",",importLegacyReportResponse.EtransNums.Select(x => x.ToString(CultureInfo.InvariantCulture)))+".");
					}
					catch(ApiException ex) {
						Log("a report was not imported: "+ex.ToLogLine());
						if(ex.Status==413 || ex.Code==ApiClaims.CodeMessageTooLarge) {
							listTooLarge.Add(path);
							continue;
						}
						if(ex.Status==422 && ex.Code==CodeUnreadable) {
							listUnreadable.Add(path);
							continue;
						}
						textLater=ex.UserDetail!="" ? ClaimsAreaRouted.GetUserText(ex) : ClaimsAreaRouted.GetPlainText(ex);
						break;//no answer, or a refusal that is not about this file
					}
				}
				if(!TryArchive(path,folderArchive)) {
					listNotMoved.Add(path);
				}
			}
			List<string> listTexts=new List<string>();
			void Add(string message,List<string> listFiles) {
				if(listFiles.Count>0) {
					listTexts.Add(Lans.g("FormClaimReports",message)+"\r\n"+string.Join(",\r\n",listFiles));
				}
			}
			if(textLater!="") {
				listTexts.Add(Lans.g("FormClaimReports",TextLater)+"\r\n"+textLater);
			}
			Add(TextNotRead,listNotRead);
			Add(TextUnreadable,listUnreadable);
			Add(TextTooLarge,listTooLarge);
			Add(TextNotMoved,listNotMoved);
			return string.Join("\r\n\r\n",listTexts);
		}

		///<summary>One key for one file, so that a report whose answer was lost is not filed twice, also one that is no X12, which the API files each time.</summary>
		private static string MakeKey(long hqClearinghouseNum,DateTime dateTimeCreated,string text) {
			byte[] arrayHash=SHA256.HashData(Encoding.UTF8.GetBytes(text));
			return "opms-report"+hqClearinghouseNum.ToString(CultureInfo.InvariantCulture)+"-"+dateTimeCreated.ToUniversalTime().Ticks.ToString("x",CultureInfo.InvariantCulture)+"-"
				+Convert.ToHexString(arrayHash,0,16).ToLowerInvariant();
		}

		///<summary>The names repeat (some connections give each download the same), and an imported file must not stay: beside one of the same name it gets a number.</summary>
		private static bool TryArchive(string path,string folderArchive) {
			try {
				string pathArchive=Path.Combine(folderArchive,Path.GetFileName(path));
				for(int i=2;File.Exists(pathArchive);i++) {
					pathArchive=Path.Combine(folderArchive,Path.GetFileNameWithoutExtension(path)+"_"+i.ToString(CultureInfo.InvariantCulture)+Path.GetExtension(path));
				}
				File.Move(path,pathArchive);
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				Log("an imported report could not be archived: "+ex.GetType().Name);
				return false;
			}
		}

		private static void Log(string line) {
			ApiLog.Write("LEGACY-SEND: "+line);
		}
	}
}
