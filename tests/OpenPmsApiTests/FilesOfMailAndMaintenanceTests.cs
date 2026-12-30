// READS-SETUP (docs/port-notes/READS-SETUP.md, section 14): the files of e-mails and of maintenance through the OpenPMS API: given with one request, read once, and nothing of them in a folder of the practice.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class FilesOfMailAndMaintenanceTests {
		private static readonly byte[] _arrayFile=Encoding.ASCII.GetBytes("%PDF-1.7 sample");
		private AreaKit _kit=null!;
		private readonly List<string> _listPaths=new List<string>();

		private void Start(ApiArea apiArea) {
			_kit=new AreaKit(apiArea);
			ApiEmail.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;
			ApiRouting.FuncIsReadRoutedOverride=x => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			ApiEmail.FuncGetSessionOverride=null;
			_kit.Dispose();
			_listPaths.ForEach(File.Delete);
		}

		///<summary>uploadEmailAttach: a name of its own for each file; the same key is the same file.</summary>
		private void ServeUpload() {
			Dictionary<string,string> dictNames=new Dictionary<string,string>();
			_kit.Api.Serve(EmailAttachStore.UploadEmailAttach,call => {
				string fileKey=(string)call.Body["FileKey"]!;
				if(!dictNames.TryGetValue(fileKey,out string? name)) {
					name="Out/20260304_"+Guid.NewGuid().ToString("N")+"_"+(string)call.Body["DisplayedFileName"]!;
					dictNames[fileKey]=name;
				}
				return new JsonObject { ["ActualFileName"]=name,["Path"]="EmailAttachments/"+name,["FileKey"]=fileKey,["Size"]=_arrayFile.Length,["Sha256"]=(string)call.Body["Sha256"]! };
			});
		}

		private void ServeFile(string path,int status) {
			_kit.Server.FuncRaw=recordedRequest => recordedRequest.PathAndQuery!="/api/v1"+path ? null : status==200
				? new FakeRawAnswer { ContentType="application/octet-stream",Body=_arrayFile }
				: new FakeRawAnswer { Status=status,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"title\":\"It isn't there.\",\"status\":"+status+",\"code\":\"file_missing\"}") };
		}

		[TestMethod]
		public void AnAttachmentsFile_IsGivenWithOneRequest_AndCanBeLookedAtBeforeTheMessageIsStored() {
			Start(ApiArea.Email);
			ServeUpload();
			_kit.TakeRequests();
			B.EmailAttach emailAttach=B.EmailAttaches.CreateAttach("letter.pdf",_arrayFile);
			CollectionAssert.AreEqual(new[] { "POST /emailattaches/Files" },_kit.TakeRequests(),"No name is asked for first.");
			(JsonObject body,byte[] file)=_kit.Api.ListFiles.Single();
			Assert.AreEqual("letter.pdf",(string)body["DisplayedFileName"]!);
			CollectionAssert.AreEqual(_arrayFile,file);
			Assert.IsTrue(ApiEmail.IsInSubfolder(emailAttach.ActualFileName),emailAttach.ActualFileName);
			string path=B.StoredFiles.TryGetAttachPath(emailAttach)!;
			_listPaths.Add(path);
			CollectionAssert.AreEqual(_arrayFile,File.ReadAllBytes(path));
			StringAssert.StartsWith(Path.GetFullPath(path),Path.GetFullPath(B.PrefC.GetTempFolderPath()),"On this computer only while the program runs.");
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>A receipt, a statement or a sheet: written by its window, and given when the message is stored or sent. After a refusal the user sends again.</summary>
		[TestMethod]
		public void AFileThatAWindowComposed_IsGivenWithTheMessage_AndByTheSameKeyAgain() {
			Start(ApiArea.Email);
			ServeUpload();
			string nameOfWindow="20260304"+Guid.NewGuid().ToString("N")+".pdf";
			string pathOfWindow=Path.Combine(B.EmailAttaches.GetAttachPath(),nameOfWindow);
			_listPaths.Add(pathOfWindow);
			File.WriteAllBytes(pathOfWindow,_arrayFile);
			List<B.EmailAttach> listEmailAttaches=new List<B.EmailAttach> { new B.EmailAttach { DisplayedFileName="Statement.pdf",ActualFileName=nameOfWindow },
				new B.EmailAttach { EmailAttachNum=5,DisplayedFileName="old.pdf",ActualFileName="Out\\old.pdf" } };
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"files_not_accepted","Files can't be stored now.");
			Assert.ThrowsExactly<ApiException>(() => ApiEmail.MoveUnallocatedAttaches(ApiEmail.GetClient(),listEmailAttaches));
			Assert.AreEqual(nameOfWindow,listEmailAttaches[0].ActualFileName);
			ApiEmail.MoveUnallocatedAttaches(ApiEmail.GetClient(),listEmailAttaches);
			Assert.AreEqual(1,_kit.Api.ListFiles.Select(x => (string)x.body["FileKey"]!).Distinct().Count());
			Assert.IsTrue(ApiEmail.IsInSubfolder(listEmailAttaches[0].ActualFileName));
			Assert.IsFalse(File.Exists(pathOfWindow));
			_listPaths.Add(B.StoredFiles.TryGetAttachPath(listEmailAttaches[0])!);
			Assert.AreEqual("Out\\old.pdf",listEmailAttaches[1].ActualFileName,"One that is stored stays.");
		}

		///<summary>Images on an SFTP server: the API puts an e-mail's file there. This computer connects to no store (here there is none, and a call would fail).</summary>
		[TestMethod]
		public void WithACloudStore_ThisComputerWritesNothingThere() {
			Start(ApiArea.Email);
			ServeUpload();
			B.Pref pref=B.Prefs.GetOne(B.PrefName.AtoZfolderUsed);
			B.Prefs.UpdateValueForKey(new B.Pref { PrefNum=pref.PrefNum,PrefName=pref.PrefName,ValueString=((int)B.DataStorageType.SftpAtoZ).ToString() });
			try {
				Assert.IsTrue(B.FileIO.FileAtoZ.IsInCloud("/Images/A/Sample1/a.png"));
				string pathTemp=B.PrefC.GetRandomTempFile(".pdf");
				File.WriteAllBytes(pathTemp,_arrayFile);
				_listPaths.Add(pathTemp);
				string nameOfWindow="20260304"+Guid.NewGuid().ToString("N")+".pdf";
				string pathOfWindow=OpenPmsDental.FileAtoZ.CombinePaths(B.EmailAttaches.GetAttachPath(),nameOfWindow);
				_listPaths.Add(pathOfWindow);
				OpenPmsDental.FileAtoZ.Copy(pathTemp,pathOfWindow,B.FileAtoZSourceDestination.LocalToAtoZ);//as Payment does with a receipt
				Assert.IsTrue(File.Exists(pathOfWindow));
				List<B.EmailAttach> listEmailAttaches=new List<B.EmailAttach> { new B.EmailAttach { DisplayedFileName="Receipt.pdf",ActualFileName=nameOfWindow } };
				ApiEmail.MoveUnallocatedAttaches(ApiEmail.GetClient(),listEmailAttaches);
				Assert.AreEqual(1,_kit.Api.ListFiles.Count);
				string path=B.StoredFiles.TryGetAttachPath(listEmailAttaches[0])!;
				_listPaths.Add(path);
				Assert.IsTrue(B.FileIO.FileAtoZ.Exists(path));
				CollectionAssert.AreEqual(_arrayFile,B.FileIO.FileAtoZ.ReadAllBytes(path));
			}
			finally {
				B.Prefs.UpdateValueForKey(pref);
			}
		}

		[TestMethod]
		public void AStoredFile_IsReadOnce_AndOneThatIsGoneIsNotFound() {
			Start(ApiArea.Email);
			B.EmailAttach emailAttach=new B.EmailAttach { EmailAttachNum=8,DisplayedFileName="letter.pdf",ActualFileName="In/20260304_"+Guid.NewGuid().ToString("N")+".pdf" };
			ServeFile("/emailattaches/8/File",404);
			Assert.IsFalse(File.Exists(B.StoredFiles.TryGetAttachPath(emailAttach)),"As with a folder: a path, and no file.");
			ServeFile("/emailattaches/8/File",200);
			//The new message that is made of one that may have been sent: its files have no number of their own yet.
			B.EmailMessage emailMessage=B.EmailMessages.CreateFromSendInDoubt(new B.EmailMessage { EmailMessageNum=3,Attachments=new List<B.EmailAttach> { emailAttach } });
			B.EmailAttach emailAttachNew=emailMessage.Attachments.Single();
			Assert.AreEqual(0,emailAttachNew.EmailAttachNum);
			string path=B.StoredFiles.TryGetAttachPath(emailAttachNew)!;
			_listPaths.Add(path);
			CollectionAssert.AreEqual(_arrayFile,File.ReadAllBytes(path));
			_kit.TakeRequests();
			Assert.AreEqual(path,B.StoredFiles.TryGetAttachPath(emailAttach));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			Assert.IsNull(B.StoredFiles.TryGetAttachPath(new B.EmailAttach { EmailAttachNum=9,ActualFileName="..\\other.pdf" }),"A name that isn't used is asked for nowhere.");
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void MaintenanceFiles_AreGivenAndRead() {
			Start(ApiArea.Maintenance);
			List<string> listAbout=new List<string>();
			_kit.Api.Serve(ApiOperations.UploadMaintFile,call => {
				listAbout.Add(string.Join("|",call.Values.Concat(new[] { "Use","FileName","Sha256" }.Select(x => (string)call.Body[x]!))));
				return new JsonObject { ["Name"]=(string)call.Body["FileName"]!,["Size"]=_arrayFile.Length,["ModifiedAt"]=null };
			});
			MaintFiles.Give(4,isStepPicture:true,"20260304-080200_gauge.jpg",_arrayFile);
			MaintFiles.Give(4,isStepPicture:false,"20260304-080200_report.pdf",_arrayFile);
			string hash=PracticeFiles.GetSha256(_arrayFile);
			CollectionAssert.AreEqual(new[] { "4|StepPicture|20260304-080200_gauge.jpg|"+hash,"4|Result|20260304-080200_report.pdf|"+hash },listAbout);
			CollectionAssert.AreEqual(_arrayFile,_kit.Api.ListFiles[1].file);
			ServeFile("/maintsteps/6/Picture",200);
			CollectionAssert.AreEqual(_arrayFile,MaintFiles.GetStepPicture(6));
			ServeFile("/maintsteps/6/Picture",404);
			Assert.IsNull(MaintFiles.GetStepPicture(6));
			ServeFile("/maintrecordvalues/9/File",200);
			string path=MaintFiles.MakeCopy(9,"20260304-080200_report.pdf")!;
			_listPaths.Add(path);
			Assert.AreEqual(".pdf",Path.GetExtension(path));
			CollectionAssert.AreEqual(_arrayFile,File.ReadAllBytes(path));
			ServeFile("/maintrecordvalues/9/File",404);
			Assert.IsNull(MaintFiles.MakeCopy(9,"20260304-080200_report.pdf"));
		}
	}
}
