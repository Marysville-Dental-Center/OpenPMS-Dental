// READS-FILES (docs/specs/api-practice-files.md): the files of a letter merge on this computer, and a template that is edited while the OpenPMS API keeps it, against a stand-in. No test starts a word
// processor: the test writes the working copy as one would. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LetterFilesTests {
		private AreaKit _kit=null!;
		private FakePracticeFiles _files=null!;
		private string _root="";

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Images);
			_files=new FakePracticeFiles();
			_kit.Server.FuncRaw=_files.Answer;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			_root=Path.Combine(Path.GetTempPath(),"opms_letters_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_root);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			_kit.Dispose();
			Directory.Delete(_root,true);
		}

		#region A merge
		[TestMethod]
		public void Merge_HasFilesOfItsOwn_AndLeavesNone() {
			using(LetterMergeFiles one=new LetterMergeFiles("recall.txt","one","recalls\\recall.doc",new byte[] { 1,2 },root:_root))
			using(LetterMergeFiles two=new LetterMergeFiles("recall.txt","two",root:_root)) {
				Assert.AreEqual("one",File.ReadAllText(one.DataPath));
				Assert.AreEqual("two",File.ReadAllText(two.DataPath));
				Assert.AreEqual("recall.txt",Path.GetFileName(one.DataPath));
				Assert.AreEqual("recall.doc",Path.GetFileName(one.TemplatePath));
				CollectionAssert.AreEqual(new byte[] { 1,2 },File.ReadAllBytes(one.TemplatePath));
				LetterMergeFiles.DeleteLeftovers(_root);
				Assert.IsTrue(File.Exists(one.DataPath),"in use");
				File.WriteAllText(one.GetPathForResult("letter.docx"),"");
			}
			Assert.AreEqual(0,Directory.GetFileSystemEntries(_root).Length);
			foreach(string name in new[] { "","..\\data.txt","C:\\data.txt" }) {
				StringAssert.Contains(Assert.Throws<ApplicationException>(() => new LetterMergeFiles(name,"",root:_root)).Message,"not the name of a file");
			}
			Assert.AreEqual(0,Directory.GetFileSystemEntries(_root).Length);
		}

		///<summary>What the word processor still has open stays, and goes when the next letter is merged.</summary>
		[TestMethod]
		public void Merge_StillOpenInTheWordProcessor_IsDeletedTheNextTime() {
			LetterMergeFiles letterMergeFiles=new LetterMergeFiles("recall.txt","one",root:_root);
			using(new FileStream(letterMergeFiles.DataPath,FileMode.Open,FileAccess.Read,FileShare.Read)) {
				letterMergeFiles.Dispose();
				Assert.IsTrue(File.Exists(letterMergeFiles.DataPath));
				LetterMergeFiles.DeleteLeftovers(_root);
				Assert.IsTrue(File.Exists(letterMergeFiles.DataPath));
			}
			LetterMergeFiles.DeleteLeftovers(_root);
			Assert.AreEqual(0,Directory.GetFileSystemEntries(_root).Length);
			//A template that is open in the practice's folder is still shown with its data.
			string pathTemplate=Path.Combine(_root,"recall.doc");
			File.WriteAllText(pathTemplate,"");
			letterMergeFiles=new LetterMergeFiles("recall.txt","one",pathOpened:pathTemplate,root:_root);
			using(new FileStream(pathTemplate,FileMode.Open,FileAccess.ReadWrite,FileShare.Read)) {
				letterMergeFiles.Dispose();
				Assert.IsTrue(File.Exists(letterMergeFiles.DataPath));
			}
			LetterMergeFiles.DeleteLeftovers(_root);
			CollectionAssert.AreEqual(new[] { pathTemplate },Directory.GetFileSystemEntries(_root));
		}

		///<summary>A template folder that the server doesn't have (folder_not_served), and files that it keeps in the database (store_not_folder): the program opens its own folder, also one of this
		///computer.</summary>
		[TestMethod]
		[DataRow("folder_not_served")]
		[DataRow("store_not_folder")]
		public void Template_NotServed_IsReadFromThePracticesFolder(string code) {
			using PrefsFilled prefsFilled=new PrefsFilled();
			string before=PrefC.GetString(PrefName.LetterMergePath);
			Prefs.UpdateValueForKey(new Pref { PrefName=nameof(PrefName.LetterMergePath),ValueString=_root });
			try {
				File.WriteAllText(Path.Combine(_root,"recall.doc"),"here");
				_files.Files["LetterTemplates/recall.doc"]=Encoding.UTF8.GetBytes("there");
				LetterMerge letterMerge=new LetterMerge { TemplateName="recall.doc" };
				Assert.AreEqual("there",Encoding.UTF8.GetString(LetterTemplates.Read(letterMerge)!));
				_files.Refused=("LetterTemplates",code);
				letterMerge.TemplateName="Recall.doc";//asked again: another name
				Assert.AreEqual("here",Encoding.UTF8.GetString(LetterTemplates.Read(letterMerge)!),code);
				Assert.IsFalse(PracticeFiles.IsServed(PracticeFolder.LetterTemplates),code);
				letterMerge.TemplateName="missing.doc";
				Assert.IsNull(LetterTemplates.Read(letterMerge));
			}
			finally {
				Prefs.UpdateValueForKey(new Pref { PrefName=nameof(PrefName.LetterMergePath),ValueString=before });
			}
		}

		private static byte[] MakeTemplate(string text,bool hasSource) {
			using MemoryStream memoryStream=new MemoryStream();
			using(ZipArchive zipArchive=new ZipArchive(memoryStream,ZipArchiveMode.Create,true)) {
				void Add(string name,string xml) {
					using StreamWriter streamWriter=new StreamWriter(zipArchive.CreateEntry(name).Open(),new UTF8Encoding(false));
					streamWriter.Write(xml);
				}
				const string W="xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"";
				Add("word/document.xml","<w:document "+W+"><w:body><w:p><w:r><w:t>"+text+"</w:t></w:r></w:p></w:body></w:document>");
				Add("word/settings.xml","<w:settings "+W+"><w:zoom w:percent=\"100\"/>"+(hasSource ? "<w:mailMerge><w:mainDocumentType w:val=\"mailingLabels\"/><w:linkToQuery/><w:dataType w:val=\"native\"/>"
					+"<w:connectString w:val=\"x\"/><w:query w:val=\"SELECT * FROM data.txt\"/><w:dataSource r:id=\"rId1\"/><w:activeRecord w:val=\"1\"/><w:odso><w:src r:id=\"rId2\"/></w:odso></w:mailMerge>" : "")
					+"</w:settings>");
				Add("word/_rels/settings.xml.rels","<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId9\" Type=\"http://example.com/attachedTemplate\" "
					+"Target=\"a.dotx\"/>"+(hasSource ? "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/mailMergeSource\" "
					+"Target=\"file:///C:\\Letters\\data.txt\" TargetMode=\"External\"/>" : "")+"</Relationships>");
			}
			return memoryStream.ToArray();
		}

		private static string ReadPart(byte[] arrayBytes,string name) {
			using ZipArchive zipArchive=new ZipArchive(new MemoryStream(arrayBytes),ZipArchiveMode.Read);
			using StreamReader streamReader=new StreamReader(zipArchive.GetEntry(name)!.Open());
			return streamReader.ReadToEnd();
		}

		[TestMethod]
		public void Template_ForgetsItsDataFile_AndNothingElse() {
			byte[] arrayBytes=DocxMailMerge.RemoveDataSource(MakeTemplate("Hello",hasSource:true));
			string settings=ReadPart(arrayBytes,"word/settings.xml");
			StringAssert.Contains(settings,"mailingLabels");
			StringAssert.Contains(settings,"w:zoom");
			StringAssert.Contains(settings,"textFile");
			foreach(string gone in new[] { "dataSource","query","connectString","odso","rId1" }) {
				Assert.IsFalse(settings.Contains(gone),gone);
			}
			string relationships=ReadPart(arrayBytes,"word/_rels/settings.xml.rels");
			StringAssert.Contains(relationships,"rId9");
			Assert.IsFalse(relationships.Contains("data.txt"),relationships);
			StringAssert.Contains(ReadPart(arrayBytes,"word/document.xml"),"Hello");
			byte[] arrayWithout=MakeTemplate("Hello",hasSource:false);
			Assert.AreSame(arrayWithout,DocxMailMerge.RemoveDataSource(arrayWithout));
			byte[] arrayOther={ 1,2,3 };
			Assert.AreSame(arrayOther,DocxMailMerge.RemoveDataSource(arrayOther),"the word processor says what is wrong with it");
		}
		#endregion A merge

		#region A template that is edited
		private LetterTemplateEditSession Start(string name) {
			return new LetterTemplateEditSession(name,_files.Files["LetterTemplates/"+name],root:_root);
		}

		[TestMethod]
		public void Template_IsReadFromTheServer() {
			_files.Files["LetterTemplates/recalls/one.docx"]=new byte[] { 1 };
			CollectionAssert.AreEqual(new byte[] { 1 },LetterTemplates.Read(new LetterMerge { TemplateName="recalls\\one.docx" }));
			Assert.IsNull(LetterTemplates.Read(new LetterMerge { TemplateName="gone.docx" }));
		}

		[TestMethod]
		public void Edit_EachSaveIsStored_WithoutTheDataFile() {
			_files.Files["LetterTemplates/recalls/one.docx"]=MakeTemplate("One",hasSource:false);
			using(LetterTemplateEditSession session=Start("recalls/one.docx")) {
				Assert.AreEqual("one.docx",Path.GetFileName(session.WorkingFilePath));
				Assert.IsFalse(session.Store(),"not changed");
				File.WriteAllBytes(session.WorkingFilePath,MakeTemplate("Two",hasSource:true));
				Assert.IsTrue(session.Store());
				byte[] arrayStored=_files.Files["LetterTemplates/recalls/one.docx"];
				StringAssert.Contains(ReadPart(arrayStored,"word/document.xml"),"Two");
				Assert.IsFalse(ReadPart(arrayStored,"word/settings.xml").Contains("dataSource"));
				Assert.IsFalse(session.Store());
				File.WriteAllBytes(session.WorkingFilePath,MakeTemplate("Three",hasSource:true));
				Assert.IsTrue(session.Store(),"over its own last save");
				Assert.AreEqual(0,LetterTemplateEditSession.FindEnded(_root).Count,"it is in use");
			}
			Assert.AreEqual(0,Directory.GetFileSystemEntries(_root).Length,"stored: nothing is left");
		}

		///<summary>Two computers edit the same template: the second save overwrites nothing, and can be kept under another name.</summary>
		[TestMethod]
		public void Edit_ByTwo_NothingIsOverwritten() {
			_files.Files["LetterTemplates/one.docx"]=MakeTemplate("One",hasSource:false);
			using LetterTemplateEditSession first=Start("one.docx");
			using LetterTemplateEditSession second=Start("one.docx");
			File.WriteAllBytes(first.WorkingFilePath,MakeTemplate("First",hasSource:false));
			File.WriteAllBytes(second.WorkingFilePath,MakeTemplate("Second",hasSource:false));
			Assert.IsTrue(first.Store());
			ApiException ex=Assert.Throws<ApiException>(() => second.Store());
			Assert.IsTrue(new LetterTemplateSavedEventArgs { Error=ex }.CanUseOtherName);
			StringAssert.Contains(ReadPart(_files.Files["LetterTemplates/one.docx"],"word/document.xml"),"First");
			Assert.IsTrue(new LetterTemplateSavedEventArgs { Error=Assert.Throws<ApiException>(() => second.Store("one.docx")) }.CanUseOtherName,"that name is in use");
			Assert.IsTrue(second.Store("two.docx"));
			StringAssert.Contains(ReadPart(_files.Files["LetterTemplates/two.docx"],"word/document.xml"),"Second");
			File.WriteAllBytes(second.WorkingFilePath,MakeTemplate("Second again",hasSource:false));
			Assert.IsTrue(second.Store(),"from now on that file");
			StringAssert.Contains(ReadPart(_files.Files["LetterTemplates/two.docx"],"word/document.xml"),"Second again");
			StringAssert.Contains(ReadPart(_files.Files["LetterTemplates/one.docx"],"word/document.xml"),"First");
		}

		///<summary>A change that couldn't be stored is still there when the program is opened again, and is stored then.</summary>
		[TestMethod]
		public void Edit_NotStored_IsFoundAgain() {
			_files.Files["LetterTemplates/one.docx"]=MakeTemplate("One",hasSource:false);
			LetterTemplateEditSession session=Start("one.docx");
			File.WriteAllBytes(session.WorkingFilePath,MakeTemplate("Two",hasSource:false));
			_files.Broken=(503,"store_unavailable");
			ApiException ex=Assert.Throws<ApiException>(() => session.Store());
			Assert.IsFalse(new LetterTemplateSavedEventArgs { Error=ex }.CanUseOtherName);
			session.Dispose();
			_files.Broken=default;
			LetterTemplateEnded ended=LetterTemplateEditSession.FindEnded(_root).Single();
			Assert.IsTrue(ended.IsChanged);
			Assert.IsFalse(ended.IsOpen);
			Assert.AreEqual("one.docx",ended.TemplateName);
			using(LetterTemplateEditSession again=new LetterTemplateEditSession(ended)) {
				Assert.IsTrue(again.Store());
			}
			StringAssert.Contains(ReadPart(_files.Files["LetterTemplates/one.docx"],"word/document.xml"),"Two");
			Assert.AreEqual(0,Directory.GetFileSystemEntries(_root).Length);
			//One that nobody wants to store is kept, and not offered again.
			session=Start("one.docx");
			File.WriteAllBytes(session.WorkingFilePath,MakeTemplate("Three",hasSource:false));
			session.Dispose();
			string? folder=LetterTemplateEditSession.FindEnded(_root).Single().PutAside();
			Assert.IsTrue(File.Exists(Path.Combine(folder!,"one.docx")));
			Assert.AreEqual(0,LetterTemplateEditSession.FindEnded(_root).Count);
		}

		[TestMethod]
		public void Edit_ByAnotherUser_IsNotStoredUnderTheirName() {
			_files.Files["LetterTemplates/one.docx"]=MakeTemplate("One",hasSource:false);
			Userod? userodWas=Security.CurUser;
			try {
				Security.CurUser=new Userod { UserNum=7,UserName="sample" };
				using LetterTemplateEditSession session=Start("one.docx");
				File.WriteAllBytes(session.WorkingFilePath,MakeTemplate("Two",hasSource:false));
				Security.CurUser=new Userod { UserNum=8,UserName="other" };
				StringAssert.Contains(Assert.Throws<ODException>(() => session.Store()).Message,"no longer signed in");
			}
			finally {
				Security.CurUser=userodWas;
			}
		}
		#endregion A template that is edited
	}
}
