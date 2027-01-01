using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness.FileIO {
	///<summary>This class is used to access files in the A to Z folder. Depending on the storage type in use, it will read/write to a local 
	///location or it will download/upload from the cloud. All methods are synchronous.</summary>
	public class FileAtoZ {
		///<summary>Remembers the computerpref.AtoZpath.  Set to empty string on startup.  If set to something else, this path will override all other paths.</summary>
		public static string LocalAtoZpath=null;

		///<summary>Only makes a call to the database on startup.  After that, just uses cached data.
		///Does not validate that the path exists except if the main one is used.  ONLY used from Client layer or S class methods that have
		///"No need to check MiddleTierRole; no call to db" and which also make sure PrefC.AtoZfolderUsed.
		///Returns Cloud AtoZ path if CloudStorage.IsCloudStorage</summary>
		public static string GetPreferredAtoZpath() {
			if(PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				return null;
			}
			else if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				if(LocalAtoZpath==null) {//on startup
					try {
						LocalAtoZpath=ComputerPrefs.LocalComputer.AtoZpath;
					}
					catch {//fails when loading plugins after switching to version 15.1 because of schema change.
						LocalAtoZpath="";
					}
				}
				//Override path.  Because it overrides all other paths, we evaluate it first.
				if(!string.IsNullOrEmpty(LocalAtoZpath)) {
					return LocalAtoZpath.Trim();
				}
				string replicationAtoZ=ReplicationServers.GetAtoZpath();
				if(!string.IsNullOrEmpty(replicationAtoZ)) {
					return GetValidPathFromString(replicationAtoZ)?.Trim();
				}
				//use this to handle possible multiple paths separated by semicolons.
				return GetValidPathFromString(PrefC.GetString(PrefName.DocPath))?.Trim();
			}
			//If you got here you are using a cloud storage method.
			return CloudStorage.AtoZPath?.Trim();
		}

		///<summary>Returns the first valid AtoZ path from the paths passed in.
		///Set documentPaths to a single path or a semicolon delimited string representing multiple paths.
		///A valid path is considered as the first path that contains a folder named 'A'.</summary>
		public static string GetValidPathFromString(string documentPaths) {
			foreach(string path in documentPaths.Split(new char[] { ';' })) {
				string tryPath=ODFileUtils.CombinePaths(path,"A");
				if(Directory.Exists(tryPath)) {
					return path;
				}
			}
			return null;
		}

		///<summary>Creates the specified directory.  Throws exceptions.</summary>
		public static void CreateDirectory(string folder) {
			if(CloudStorage.IsCloudStorage) {
				return;//There is no need to create directories in cloud mode.  Folders automatically get created when creating files.
			}
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.CreateDirectory,folder);
			Directory.CreateDirectory(folder);
		}

		///<summary>Creates the specified directory.  Throws exceptions.
		///This method will dynamically prepend the correct AtoZ path to the folder path provided.
		///E.g. passing in 'EmailImages' as the value for folder might create the folder '\\server\OpenDentImages\EmailImages\'.
		///folder can also be set to a relative path like 'EmailImages\lists\images' which creates '\\server\OpenDentImages\EmailImages\lists\images'.</summary>
		public static void CreateDirectoryRelative(string folder) {
			if(CloudStorage.IsCloudStorage) {
				return;//There is no need to create directories in cloud mode.  Folders automatically get created when creating files.
			}
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.CreateDirectory,folder);
			Directory.CreateDirectory(CombinePaths(GetPreferredAtoZpath(),folder));
		}

		///<summary>Whether the file is in the practice's cloud store. A file in this computer's temporary folder is not, wherever the practice keeps its files: a copy that the OpenPMS API gave, or an e-mail's file
		///that is given to it (READS-SETUP).</summary>
		public static bool IsInCloud(string fileFullPath) {
			return CloudStorage.IsCloudStorage && !(fileFullPath??"").Replace('/','\\').StartsWith(PrefC.GetTempFolderPath().TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);
		}

		///<summary>Returns the string contents of the file. Sychronous for cloud storage.</summary>
		public static string ReadAllText(string fileFullPath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Read,fileFullPath);
			if(IsInCloud(fileFullPath)) {
				byte[] byteArray=CloudStorage.Download(Path.GetDirectoryName(fileFullPath),Path.GetFileName(fileFullPath));
				return Encoding.UTF8.GetString(byteArray);
			}
			else {//Not cloud
				return File.ReadAllText(fileFullPath);
			}
		}

		///<summary>Returns the byte contents of the file. Sychronous for cloud storage.</summary>
		public static byte[] ReadAllBytes(string fileFullPath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Read,fileFullPath);
			if(IsInCloud(fileFullPath)) {
				byte[] byteArray=CloudStorage.Download(Path.GetDirectoryName(fileFullPath),Path.GetFileName(fileFullPath));
				return byteArray;
			}
			else {//Not cloud
				return File.ReadAllBytes(fileFullPath);
			}
		}

		///<summary>Writes or uploads the text to the specified file name.  Sychronous for cloud storage.  Throws exceptions.</summary>
		public static void WriteAllText(string fileFullPath,string contents) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Write,fileFullPath);
			if(IsInCloud(fileFullPath)) {
				CloudStorage.Upload(Path.GetDirectoryName(fileFullPath),Path.GetFileName(fileFullPath),Encoding.UTF8.GetBytes(contents));
			}
			else {//Not cloud
				File.WriteAllText(fileFullPath,contents);
			}
		}

		///<summary>Writes or uploads the text to the specified file name.  Sychronous for cloud storage.  Throws exceptions.
		///This method will dynamically prepend the correct AtoZ path to the folder path provided.
		///E.g. passing in 'EmailImages' as the value for folder might create a file within the folder '\\server\OpenDentImages\EmailImages\[fileName]'.
		///folder can be set to a relative path like 'EmailImages\lists\images' which creates '\\server\OpenDentImages\EmailImages\lists\images\[fileName]'.</summary>
		public static void WriteAllTextRelative(string folder,string fileName,string contents) {
			WriteAllText(CombinePaths(GetPreferredAtoZpath(),folder,fileName),contents);
		}

		///<summary>Writes or uploads the bytes to the specified file name. Sychronous for cloud storage.</summary>
		public static void WriteAllBytes(string fileFullPath,byte[] byteArray) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Write,fileFullPath);
			if(IsInCloud(fileFullPath)) {
				CloudStorage.Upload(Path.GetDirectoryName(fileFullPath),Path.GetFileName(fileFullPath),byteArray);
			}
			else {//Not cloud
				File.WriteAllBytes(fileFullPath,byteArray);
			}
		}

		///<summary>Gets a list of the files in the specified directory.  Throws exceptions.</summary>
		public static List<string> GetFilesInDirectory(string folderFullPath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.List,folderFullPath);
			if(CloudStorage.IsCloudStorage) {
				return CloudStorage.ListFolderContents(folderFullPath);
			}
			return Directory.GetFiles(folderFullPath).ToList();
		}

		///<summary>Gets a list of the files in the specified directory.  Throws exceptions.
		///This method will dynamically prepend the correct AtoZ path to the folder path provided.
		///E.g. passing in 'EmailImages' as the value for folder might return files within the folder '\\server\OpenDentImages\EmailImages\'.
		///folder can also be set to a relative path like 'EmailImages\lists\images' which searches '\\server\OpenDentImages\EmailImages\lists\images'.</summary>
		public static List<string> GetFilesInDirectoryRelative(string folder) {
			return GetFilesInDirectory(CombinePaths(GetPreferredAtoZpath(),folder));
		}

		///<summary>Use this instead of ODFileUtils.CombinePaths when the path is in the A to Z folder.</summary>
		public static string CombinePaths(params string[] paths) {
			return CloudStorage.PathTidy(ODFileUtils.CombinePaths(paths));
		}

		///<summary>Use this instead of ODFileUtils.AppendSuffix when the path is in the A to Z folder.</summary>
		public static string AppendSuffix(string fileFullPath,string suffix) {
			return CloudStorage.PathTidy(ODFileUtils.AppendSuffix(fileFullPath,suffix));
		}

		///<summary>Returns true if the file exists.  Sychronous for cloud storage. Throws exceptions.</summary>
		public static bool Exists(string fileFullPath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Exists,fileFullPath);
			if(IsInCloud(fileFullPath)) {
				return CloudStorage.FileExists(fileFullPath);
			}
			return File.Exists(fileFullPath);
		}

		///<summary>Returns true if the file exists.  Sychronous for cloud storage. Throws exceptions.
		///This method will dynamically prepend the correct AtoZ path to the folder path provided.
		///E.g. passing in 'EmailImages' as the value for folder might create the folder '\\server\OpenDentImages\EmailImages\'.
		///folder can also be set to a relative path like 'EmailImages\lists\images' which creates '\\server\OpenDentImages\EmailImages\lists\images'.</summary>
		public static bool ExistsRelative(string folder,string fileName) {
			return Exists(CombinePaths(GetPreferredAtoZpath(),folder,fileName));
		}

		///<summary>The first parameter, 'sourceFileName', must be a file that exists. Sychronous for cloud storage.</summary>
		public static void Copy(string sourceFileName,string destinationFileName,FileAtoZSourceDestination sourceDestination,bool isFolder=false,
			bool doOverwrite=false) {
			using FileMonitorScope fileMonitorScope=FileMonitor.BeginTransfer(FileMonitorAction.Copy,sourceFileName,destinationFileName);
			if(CloudStorage.IsCloudStorage && !IsLocalCopy(sourceFileName,destinationFileName,ref sourceDestination)) {
				sourceFileName=CloudStorage.PathTidy(sourceFileName);
				destinationFileName=CloudStorage.PathTidy(destinationFileName);
				if(sourceDestination==FileAtoZSourceDestination.AtoZToAtoZ) {
					CloudStorage.Copy(sourceFileName,destinationFileName);
				}
				else if(sourceDestination==FileAtoZSourceDestination.LocalToAtoZ) {
					CloudStorage.Upload(Path.GetDirectoryName(destinationFileName),Path.GetFileName(destinationFileName),
						File.ReadAllBytes(sourceFileName));
				}
				else if(sourceDestination==FileAtoZSourceDestination.AtoZToLocal) {
					byte[] byteArray=CloudStorage.Download(Path.GetDirectoryName(sourceFileName),Path.GetFileName(sourceFileName));
					//Run in a progress window that the user cancelled during the download (an export, a temp copy to open): no local file (S3a-1b).
					ODCancellation.ThrowIfCancellationRequested();
					File.WriteAllBytes(destinationFileName,byteArray);
				}
				else {
					throw new Exception("Unsupported "+nameof(FileAtoZSourceDestination)+": "+sourceDestination);
				}
			}
			else {//Not cloud
				File.Copy(sourceFileName,destinationFileName,doOverwrite);
			}
		}

		///<summary>For a copy of a practice with a cloud store: true when both files are on this computer. Else sourceDestination says which of them is, also for one that was meant for the store and stays here
		///(IsInCloud).</summary>
		public static bool IsLocalCopy(string sourceFileName,string destinationFileName,ref FileAtoZSourceDestination sourceDestination) {
			bool isSourceHere=sourceDestination==FileAtoZSourceDestination.LocalToAtoZ || !IsInCloud(sourceFileName);
			bool isDestinationHere=sourceDestination==FileAtoZSourceDestination.AtoZToLocal || !IsInCloud(destinationFileName);
			if(isSourceHere!=isDestinationHere) {
				sourceDestination=isSourceHere ? FileAtoZSourceDestination.LocalToAtoZ : FileAtoZSourceDestination.AtoZToLocal;
			}
			return isSourceHere && isDestinationHere;
		}

		public static void Move(string sourceFileFullPath,string destinationFileFullPath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.BeginTransfer(FileMonitorAction.Move,sourceFileFullPath,destinationFileFullPath);
			if(CloudStorage.IsCloudStorage) {
				CloudStorage.Move(sourceFileFullPath,destinationFileFullPath,hasExceptions:true);
			}
			else {
				File.Move(sourceFileFullPath,destinationFileFullPath);
			}
		}

		///<summary>Deletes the file. Sychronous for cloud storage.</summary>
		public static void Delete(string fileFullPath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Delete,fileFullPath);
			if(IsInCloud(fileFullPath)) {
				CloudStorage.Delete(fileFullPath);
			}
			else {
				File.Delete(fileFullPath);
			}
		}

		///<summary>Returns true if the directory exists.  Sychronous for cloud storage.  Throws exceptions.</summary>
		public static bool DirectoryExists(string folderFullPath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Exists,folderFullPath);
			if(CloudStorage.IsCloudStorage) {
				return CloudStorage.FileExists(folderFullPath);
			}
			return Directory.Exists(folderFullPath);
		}

		///<summary>Returns true if the directory exists.  Sychronous for cloud storage.  Throws exceptions.
		///This method will dynamically prepend the correct AtoZ path to the folder path provided.
		///E.g. passing in 'EmailImages' as the value for folder might search for the folder '\\server\OpenDentImages\EmailImages\'.
		///folder can also be set to a relative path like 'EmailImages\lists\images' which searches for '\\server\OpenDentImages\EmailImages\lists\images'.</summary>
		public static bool DirectoryExistsRelative(string folder) {
			return DirectoryExists(CombinePaths(GetPreferredAtoZpath(),folder));
		}

		///<summary>Returns null if the the image could not be downloaded. Sychronous.</summary>
		public static Bitmap GetImage(string imagePath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Read,imagePath);
			if(IsInCloud(imagePath)) {
				byte[] byteArray=CloudStorage.Download(Path.GetDirectoryName(imagePath),Path.GetFileName(imagePath));
				if(byteArray==null || byteArray.Length<2){
					return null;
				}
				return PictureFile.Open(byteArray);
			}
			//Not cloud
			return PictureFile.Open(imagePath);
		}

		///<summary>Returns null if the the image could not be downloaded. Sychronous.</summary>
		public static Bitmap GetBitmap128(string imagePath) {
			using FileMonitorScope fileMonitorScope=FileMonitor.Begin(FileMonitorAction.Read,imagePath);
			if(CloudStorage.IsCloudStorage) {
				Byte[] byteArray=CloudStorage.GetThumbnail(Path.GetDirectoryName(imagePath),Path.GetFileName(imagePath));
				if(byteArray==null || byteArray.Length < 2) {
					return null;
				}
				using(MemoryStream stream=new MemoryStream(byteArray)) {
					return ImageHelper.GetBitmapSquare((Bitmap)Image.FromStream(stream),128);
				}
			}
			//Not cloud
			return ImageHelper.GetBitmapSquare(PictureFile.Open(imagePath),128);
		}

	}
}

namespace OpenPmsDentalBusiness {
	///<summary>Used to specify where the files are coming from and going when copying.</summary>
	public enum FileAtoZSourceDestination {
		///<summary>Copying a local file to AtoZ folder. Equivalent to 'upload.'</summary>
		LocalToAtoZ,
		///<summary>Copying an AtoZ file to a local file. Equivalent to 'download'.</summary>
		AtoZToLocal,
		///<summary>Copying an AtoZ file to another AtoZ file. Equivalent to 'download' then 'upload'.</summary>
		AtoZToAtoZ
	}

}
