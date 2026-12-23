// What the LEGACY-SEND tests share (docs/specs/legacy-claims-sending.md, section 13; docs/port-notes/LEGACY-LS0.md): stand-ins for the claim connections, so
// no test reaches a vendor, starts a vendor's program or shows a message box. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalStorage;

namespace BCLAIMTests {
	///<summary>A folder of one test under the system temp folder, with an export and a report folder. Dispose deletes it and puts every seam back.</summary>
	public sealed class LegacySendKit:IDisposable {
		public readonly string Folder=Path.Combine(Path.GetTempPath(),"legacysend_"+Guid.NewGuid().ToString("N"));
		public string ExportPath => Path.Combine(Folder,"Export");
		public string ResponsePath => Path.Combine(Folder,"Reports");
		public string NotSentPath => Path.Combine(ExportPath,ClaimExportFolder.FolderNotSent);

		public LegacySendKit() {
			Directory.CreateDirectory(ExportPath);
			Directory.CreateDirectory(ResponsePath);
			//Nothing is reached or run, whatever a test forgets.
			ClaimHandOver.FuncPostForTests=(url,contentType,arrayBytes) => throw new InvalidOperationException("Test: no post was expected.");
			ClaimHandOver.FuncSftpForTests=(host,port) => throw new InvalidOperationException("Test: no SFTP connection was expected.");
			WebMD.FuncRunForTests=x => throw new InvalidOperationException("Test: "+x.FileName+" is not run.");
		}

		public Clearinghouse NewClearinghouse(EclaimsCommBridge eclaimsCommBridge) {
			return new Clearinghouse { Description="Synthetic clearinghouse",CommBridge=eclaimsCommBridge,Eformat=ElectronicClaimFormat.x837D_5010_dental,
				ExportPath=ExportPath,ResponsePath=ResponsePath,LoginID="synlogin",Password="synpass",ISA08="SYNRECEIVER",IsClaimExportAllowed=true };
		}

		///<summary>A batch's file in the export folder (or folder), written ageMinutes ago.</summary>
		public string WriteBatch(int batchNum,string text,int ageMinutes=0,string? folder=null) {
			string path=Path.Combine(folder??ExportPath,"claims"+batchNum+".txt");
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllText(path,text,Encoding.ASCII);
			File.SetLastWriteTime(path,DateTime.Now.AddMinutes(-ageMinutes));
			return path;
		}

		public static List<string> GetNames(string folder) {
			return Directory.Exists(folder) ? Directory.GetFiles(folder).Select(x => Path.GetFileName(x)).OrderBy(x => x,StringComparer.Ordinal).ToList() : new List<string>();
		}

		public void Dispose() {
			ClaimHandOver.FuncPostForTests=null;
			ClaimHandOver.FuncSftpForTests=null;
			WebMD.FuncRunForTests=null;
			Directory.Delete(Folder,true);
		}
	}

	///<summary>An SFTP server in memory. ActionBefore sees each step before it is done, ActionAfter once it is; either may throw.</summary>
	public class FakeSftp:ISftpSession {
		public readonly Dictionary<string,byte[]> DictFiles=new Dictionary<string,byte[]>(StringComparer.Ordinal);
		public Action<string,string>? ActionBefore;
		public Action<string,string>? ActionAfter;

		private void Do(string step,string path,Action action) {
			ActionBefore?.Invoke(step,path);
			action();
			ActionAfter?.Invoke(step,path);
		}

		public void Connect() {
			Do("connect","",() => { });
		}

		public List<SftpEntry> ListDirectory(string path) {
			ActionBefore?.Invoke("list",path);
			return DictFiles.Keys.Where(x => x.StartsWith(path,StringComparison.Ordinal) && !x.Substring(path.Length).Contains('/'))
				.Select(x => new SftpEntry(x.Substring(path.Length),x,false)).ToList();
		}

		public byte[] DownloadFile(string remotePath) {
			ActionBefore?.Invoke("download",remotePath);
			return DictFiles[remotePath];
		}

		public void UploadFile(string localPath,string remotePath) {
			Do("upload",remotePath,() => DictFiles[remotePath]=File.ReadAllBytes(localPath));
		}

		public void RenameFile(string oldPath,string newPath) {
			Do("rename",newPath,() => {
				DictFiles[newPath]=DictFiles[oldPath];
				DictFiles.Remove(oldPath);
			});
		}

		public void DeleteFile(string remotePath) {
			Do("delete",remotePath,() => DictFiles.Remove(remotePath));
		}

		public void ChangePermissions(string remotePath,short mode) {
		}

		public void Dispose() {
		}

		public List<string> GetTexts(string folder) {
			return DictFiles.Where(x => x.Key.StartsWith(folder,StringComparison.Ordinal) && !x.Key.Substring(folder.Length).Contains('/'))
				.Select(x => Encoding.ASCII.GetString(x.Value)).ToList();
		}
	}
}
