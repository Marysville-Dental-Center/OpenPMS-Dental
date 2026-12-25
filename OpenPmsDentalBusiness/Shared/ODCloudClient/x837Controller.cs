using System;
using System.IO;
using System.Windows.Forms;
using CodeBase;

namespace OpenPmsDentalBusiness.Eclaims {

	public partial class x837Controller {
		///<summary>Func that abstracts Lans.g.</summary>
		private static Func<string,string,string> _lans_g=(sender,text) => text;

		///<summary>Where the copy of a batch's file is kept: beside the export folder's files, not in a computer's own folder there.</summary>
		public static string GetArchivePath(string fileName) {
			string direct=Path.GetDirectoryName(fileName).Replace("\\"+ODEnvironment.MachineName,"");
			return ODFileUtils.CombinePaths(direct,"archive",Path.GetFileName(fileName));
		}

		///<summary>Copies the given file to an archive directory within the same directory as the file.</summary>
		public static void CopyToArchive(string fileName,bool doThrow=false) {
			string archiveDir=Path.GetDirectoryName(GetArchivePath(fileName));
			try {
				if(!Directory.Exists(archiveDir)) {
					Directory.CreateDirectory(archiveDir);
				}
				File.Copy(fileName,GetArchivePath(fileName),true);
			}
			catch(Exception ex) {
				string error=_lans_g("FormClaimsSend","Unable to copy file to the archive directory. Check to make sure you have "
					+"permission to modify the archive located at")+" "+archiveDir+"\r\n\r\n"+_lans_g("FormClaimsSend","Error message:")+" "
					+ex.Message;
				if(doThrow) {
					throw new ODException(error,ODException.ErrorCodes.ClaimArchiveFailed);
				}
				MessageBox.Show(error);
			}
		}
	}
}
