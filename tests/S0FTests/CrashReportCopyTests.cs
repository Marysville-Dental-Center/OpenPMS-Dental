// CRASH-FOLDER (docs/specs/crash-report-folder.md, section 3): the copies of the crash reports in the practice's folder: kept while the folder is gone, each made once, never over another, never waited for. On temporary
// folders; one test takes its rights to a folder away and gives them back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace S0FTests {
	[TestClass]
	public class CrashReportCopyTests {
		private static readonly TimeSpan _wait=TimeSpan.FromSeconds(30);
		private string _root="";
		private string _local="";
		private string _shared="";

		[TestInitialize]
		public void TestInitialize() {
			_root=Path.Combine(Path.GetTempPath(),"CrashReportCopyTests-"+Guid.NewGuid().ToString("N"));
			_local=Path.Combine(_root,"local");
			_shared=Path.Combine(_root,"shared");
			Directory.CreateDirectory(_shared);
			CrashReport.FolderOverride=_local;
		}

		[TestCleanup]
		public void TestCleanup() {
			CrashReportCopies.WaitUntilDone(_wait);
			CrashReportCopies.ActionCreateOverride=null;
			CrashReport.FolderOverride=null;
			Directory.Delete(_root,true);
		}

		private static string WriteReport(bool isTerminating=false) {
			Exception exception;
			try {
				throw new IOException("Zzyzx");
			}
			catch(Exception ex) {
				exception=ex;
			}
			string path=CrashReport.Write(exception,"Unhandled exception",isTerminating);
			Assert.IsTrue(File.Exists(path),"The report is on the computer, whatever becomes of its copy.");
			return path;
		}

		private static void WaitForCopies() {
			Assert.IsTrue(CrashReportCopies.WaitUntilDone(_wait));
		}

		private string[] GetWaiting() {
			string folder=Path.Combine(_local,"ToCopy");
			return Directory.Exists(folder) ? Directory.GetFiles(folder,"crash-*") : new string[0];
		}

		///<summary>What the setting is taken for, and a start of the program.</summary>
		private static void SetFolder(string folder) {
			CrashReportCopies.Learn(folder);
			WaitForCopies();
		}

		[TestMethod]
		public void AReport_IsCopied_UnderANameOfItsOwn_AndTheOriginalStays() {
			SetFolder(_shared);
			string path=WriteReport();
			WaitForCopies();
			string pathCopy=Directory.GetFiles(_shared).Single();
			string name=Path.GetFileName(path).Substring("crash-".Length);
			Assert.AreEqual("crash-"+Environment.MachineName+"-"+name,Path.GetFileName(pathCopy),"The computer, the time and the process.");
			string text=File.ReadAllText(pathCopy);
			StringAssert.Contains(text,Path.GetFileName(path));
			Assert.IsFalse(text.Contains("Zzyzx"),text);
			StringAssert.Contains(File.ReadAllText(path),"Zzyzx");
			Assert.AreEqual(0,GetWaiting().Length);
			CrashReportCopies.Start();
			WaitForCopies();
			Assert.AreEqual(1,Directory.GetFiles(_shared).Length,"Once.");
		}

		[TestMethod]
		public void NoFolder_IsAsBefore() {
			SetFolder("");
			WriteReport();
			WaitForCopies();
			Assert.AreEqual(0,GetWaiting().Length);
			Assert.AreEqual(0,Directory.GetFiles(_shared).Length);
		}

		///<summary>Before the first sign-in ever nobody knows the folder: the copy waits until it is known. Afterwards the computer knows it before each sign-in.</summary>
		[TestMethod]
		public void ACrashBeforeTheSignIn_IsCopied() {
			Assert.IsNull(CrashReportCopies.GetKnownFolder());
			WriteReport();
			WaitForCopies();
			Assert.AreEqual(1,GetWaiting().Length);
			SetFolder(_shared);
			Assert.AreEqual(1,Directory.GetFiles(_shared).Length);
			Assert.AreEqual(_shared,CrashReportCopies.GetKnownFolder(),"Kept on the computer.");
			WriteReport();
			WaitForCopies();
			Assert.AreEqual(2,Directory.GetFiles(_shared).Length,"Without the setting being read again.");
		}

		///<summary>A crash that ends the program copies nothing: the next start does.</summary>
		[TestMethod]
		public void ACrashThatEndsTheProgram_IsCopiedAtTheNextStart() {
			SetFolder(_shared);
			WriteReport(isTerminating:true);
			WaitForCopies();
			Assert.AreEqual(0,Directory.GetFiles(_shared).Length);
			Assert.AreEqual(1,GetWaiting().Length);
			CrashReportCopies.Start();
			WaitForCopies();
			Assert.AreEqual(1,Directory.GetFiles(_shared).Length);
		}

		[TestMethod]
		public void TheFolderIsGone_TheyWait_AndAreCopiedWhenItIsBack() {
			SetFolder(_shared);
			Directory.Delete(_shared);
			WriteReport();
			WaitForCopies();
			WriteReport();
			WaitForCopies();
			Assert.AreEqual(2,GetWaiting().Count(x => x.EndsWith(".txt")));
			Assert.IsFalse(Directory.Exists(_shared),"It isn't made.");
			Directory.CreateDirectory(_shared);
			CrashReportCopies.Start();
			WaitForCopies();
			Assert.AreEqual(2,Directory.GetFiles(_shared).Length);
			Assert.AreEqual(0,GetWaiting().Length);
		}

		///<summary>The rights that a practice should give: to make a file, and nothing else. Without that one the copies wait.</summary>
		[TestMethod]
		public void TheRightToCreateFiles_IsEnough_AndWithoutItTheyWait() {
			DirectoryInfo directoryInfo=new DirectoryInfo(_shared);
			SecurityIdentifier user=WindowsIdentity.GetCurrent().User!;
			FileSystemAccessRule ruleAll=new FileSystemAccessRule(user,FileSystemRights.CreateFiles|FileSystemRights.ListDirectory|FileSystemRights.ReadData|FileSystemRights.Delete
				|FileSystemRights.DeleteSubdirectoriesAndFiles|FileSystemRights.AppendData|FileSystemRights.WriteAttributes|FileSystemRights.WriteExtendedAttributes,
				InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Deny);
			FileSystemAccessRule ruleAllButCreate=new FileSystemAccessRule(user,FileSystemRights.ListDirectory|FileSystemRights.DeleteSubdirectoriesAndFiles,
				InheritanceFlags.None,PropagationFlags.None,AccessControlType.Deny);
			FileSystemAccessRule ruleFiles=new FileSystemAccessRule(user,FileSystemRights.ReadData|FileSystemRights.WriteData|FileSystemRights.AppendData|FileSystemRights.Delete,
				InheritanceFlags.ObjectInherit,PropagationFlags.InheritOnly,AccessControlType.Deny);
			void Change(Action<DirectorySecurity> action) {
				DirectorySecurity directorySecurity=directoryInfo.GetAccessControl();
				action(directorySecurity);
				directoryInfo.SetAccessControl(directorySecurity);
			}
			SetFolder(_shared);
			Change(x => x.AddAccessRule(ruleAll));
			try {
				WriteReport();
				WaitForCopies();
				Assert.AreEqual(1,GetWaiting().Length,"No right to write.");
				Assert.AreNotEqual("",OpenPmsDentalBusiness.CrashFolder.GetFolderProblem(_shared));
				Change(x => x.RemoveAccessRuleSpecific(ruleAll));
				Change(x => {
					x.AddAccessRule(ruleAllButCreate);
					x.AddAccessRule(ruleFiles);
				});
				Assert.ThrowsExactly<UnauthorizedAccessException>(() => Directory.GetFiles(_shared),"The folder can't be listed.");
				Assert.AreEqual("",OpenPmsDentalBusiness.CrashFolder.GetFolderProblem(_shared));
				CrashReportCopies.Start();
				WaitForCopies();
				Assert.AreEqual(0,GetWaiting().Length);
			}
			finally {
				Change(x => {
					x.RemoveAccessRuleSpecific(ruleAll);
					x.RemoveAccessRuleSpecific(ruleAllButCreate);
					x.RemoveAccessRuleSpecific(ruleFiles);
				});
			}
			string path=Directory.GetFiles(_shared).Single();
			StringAssert.StartsWith(Path.GetFileName(path),"crash-");
			Assert.IsTrue(new FileInfo(path).Length>0,"Whole, and the file of the check is gone.");
		}

		///<summary>Two computers at once, here two folders on one: none takes the other's place, and a name that is there already is left as it is.</summary>
		[TestMethod]
		public void WhatIsInTheFolder_IsNeverReplaced() {
			SetFolder(_shared);
			string path=WriteReport(isTerminating:true);
			string pathWaiting=GetWaiting().Single();
			string pathOfAnother=Path.Combine(_shared,Path.GetFileName(path));//the same moment and process number, on another computer
			File.WriteAllText(pathOfAnother,"another computer's");
			CrashReportCopies.Start();
			WaitForCopies();
			Assert.AreEqual("another computer's",File.ReadAllText(pathOfAnother));
			Assert.AreEqual(2,Directory.GetFiles(_shared).Length);
			string pathCopy=Path.Combine(_shared,Path.GetFileName(pathWaiting));
			File.WriteAllText(pathWaiting,"the same once more");
			CrashReportCopies.Start();
			WaitForCopies();
			StringAssert.Contains(File.ReadAllText(pathCopy),"Crash report (copy)");
			Assert.AreEqual(0,GetWaiting().Length,"It is there: nothing waits.");
		}

		///<summary>A copy that was cut off in the middle can't be mended there: it goes once more under another name.</summary>
		[TestMethod]
		public void ACopyThatWasCutOff_GoesOnceMore() {
			SetFolder(_shared);
			int count=0;
			CrashReportCopies.ActionCreateOverride=(path,arrayBytes,actionMade) => {
				count++;
				using FileStream fileStream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);
				actionMade();
				fileStream.Write(arrayBytes,0,10);
				throw new IOException("The network is gone.");
			};
			WriteReport();
			WaitForCopies();
			Assert.AreEqual(1,count);
			CrashReportCopies.ActionCreateOverride=null;
			CrashReportCopies.Start();
			WaitForCopies();
			string[] arrayFiles=Directory.GetFiles(_shared);
			Assert.AreEqual(2,arrayFiles.Length);
			Assert.AreEqual(1,arrayFiles.Count(x => x.EndsWith("-2.txt") && new FileInfo(x).Length>100));
			//A program that was ended while it copied leaves its mark.
			string pathCopied=arrayFiles.Single(x => x.EndsWith("-2.txt"));
			WriteReport(isTerminating:true);
			string pathWaiting=GetWaiting().Single();
			File.Move(pathWaiting,Path.ChangeExtension(pathWaiting,".sending"));
			CrashReportCopies.Start();
			WaitForCopies();
			Assert.AreEqual(2,Directory.GetFiles(_shared).Count(x => x.EndsWith("-2.txt")));
			Assert.AreEqual(0,GetWaiting().Length);
			Assert.IsTrue(File.Exists(pathCopied));
		}

		///<summary>A folder that doesn't answer holds up nobody: neither the report nor a second one nor the next look at the setting.</summary>
		[TestMethod]
		public void AFolderThatIsSlow_IsNotWaitedFor() {
			SetFolder(_shared);
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			CrashReportCopies.ActionCreateOverride=(path,arrayBytes,actionMade) => {
				manualResetEventSlim.Wait(_wait);
				File.WriteAllBytes(path,arrayBytes);
			};
			try {
				Stopwatch stopwatch=Stopwatch.StartNew();
				WriteReport();
				WriteReport();
				CrashReportCopies.Learn(_shared);
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(10),stopwatch.Elapsed.ToString());
				Assert.IsFalse(CrashReportCopies.WaitUntilDone(TimeSpan.Zero));
				Assert.AreEqual(0,Directory.GetFiles(_shared).Length);
			}
			finally {
				manualResetEventSlim.Set();
			}
			WaitForCopies();
			Assert.AreEqual(2,Directory.GetFiles(_shared).Length);
		}

		///<summary>Another program of the same Windows user copies them just now: this one leaves them alone, and the next start finds what is left.</summary>
		[TestMethod]
		public void TwoPrograms_DoNotCopyAtOnce() {
			SetFolder(_shared);
			WriteReport(isTerminating:true);
			using(new FileStream(Path.Combine(_local,"ToCopy","copying.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)) {
				CrashReportCopies.Start();
				WaitForCopies();
				Assert.AreEqual(0,Directory.GetFiles(_shared).Length);
				Assert.AreEqual(1,GetWaiting().Length);
			}
			CrashReportCopies.Start();
			WaitForCopies();
			Assert.AreEqual(1,Directory.GetFiles(_shared).Length);
		}

		[TestMethod]
		public void NoMoreThan50Wait() {
			SetFolder(Path.Combine(_root,"gone"));
			string folder=Path.Combine(_local,"ToCopy");
			Directory.CreateDirectory(folder);
			for(int i=0;i<CrashReportCopies.WaitingKept+3;i++) {
				string path=Path.Combine(folder,"crash-PC-20200101-000000-"+i.ToString("000")+"-1.txt");
				File.WriteAllText(path,"old");
				File.SetLastWriteTimeUtc(path,new DateTime(2020,1,1).AddMinutes(i));
			}
			WriteReport(isTerminating:true);
			Assert.AreEqual(CrashReportCopies.WaitingKept,GetWaiting().Length);
			Assert.IsTrue(GetWaiting().Any(x => x.Contains(Environment.MachineName)),"The new one is among them.");
			SetFolder("");
			Assert.AreEqual(0,GetWaiting().Length,"No copies are wanted any more.");
		}

		[TestMethod]
		public void TheProgram_CopiesAtItsStart_AndLearnsTheFolderWithTheSettings() {
			string entry=File.ReadAllText(S0FDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","ProgramEntry.cs")));
			StringAssert.Contains(entry,"CrashReportMask.FuncDescribe=CrashFolder.Describe;");
			Assert.IsTrue(entry.IndexOf("CrashFreezeWatch.TakeLeft();")<entry.IndexOf("CrashReportCopies.Start();"));
			Assert.IsTrue(entry.IndexOf("CrashFreezeWatch.Start();")<entry.IndexOf("Application.Run(formOpenDental);") && entry.Contains("CrashFreezeWatch.Start();"));
			string mainWindow=File.ReadAllText(S0FDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","FormOpenDental.cs")));
			Assert.AreEqual(2,mainWindow.Split("CrashFolder.Learn();").Length-1,"When the lists are read, and when another computer changed a setting.");
			StringAssert.Contains(mainWindow,"CrashFreezeWatch.Stop();");
		}
	}
}
