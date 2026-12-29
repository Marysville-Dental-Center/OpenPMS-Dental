// READS-FILES (docs/specs/api-practice-files.md): the files that a page of the wiki links to, through the OpenPMS API against a stand-in: which links are files of the wiki, and the read-only copy.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WikiFilesTests {
		private const string ROOT="\\\\files.example.com\\Images";
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();
		private readonly Dictionary<string,string> _dictPrefs=new Dictionary<string,string>();
		private AreaKit _kit=null!;
		private FakePracticeFiles _files=null!;
		private string _folder="";

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Images);
			_files=new FakePracticeFiles();
			_kit.Server.FuncRaw=_files.Answer;
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			SetPref(PrefName.AtoZfolderUsed,((int)DataStorageType.LocalAtoZ).ToString());
			SetPref(PrefName.DocPath,ROOT+"\\;D:\\Images");
			_folder=Path.Combine(Path.GetTempPath(),"opms_wiki_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			foreach(KeyValuePair<string,string> keyValuePair in _dictPrefs) {
				Prefs.UpdateValueForKey(new Pref { PrefName=keyValuePair.Key,ValueString=keyValuePair.Value });
			}
			_prefsFilled.Dispose();
			_kit.Dispose();
			Directory.Delete(_folder,true);
		}

		private void SetPref(PrefName prefName,string value) {
			_dictPrefs[prefName.ToString()]=PrefC.GetString(prefName);
			Prefs.UpdateValueForKey(new Pref { PrefName=prefName.ToString(),ValueString=value });
		}

		[TestMethod]
		public void Link_IsAFileOfTheWiki_OnlyInsideItsFolder() {
			Assert.AreEqual("plan.pdf",WikiFiles.GetName(ROOT+"\\Wiki\\plan.pdf"));
			Assert.AreEqual("Plans/fire drill.pdf",WikiFiles.GetName("//FILES.example.com/images/wiki/Plans/fire drill.pdf"));
			Assert.AreEqual("a.png",WikiFiles.GetName("d:\\images\\Wiki\\a.png"));
			foreach(string? elsewhere in new[] { null,"","plan.pdf",ROOT+"\\Forms\\plan.pdf",ROOT+"\\Wiki",ROOT+"\\Wiki\\",ROOT+"\\WikiOld\\plan.pdf",ROOT+"\\Wiki\\..\\Forms\\plan.pdf","C:\\Wiki\\plan.pdf" }) {
				Assert.IsNull(WikiFiles.GetName(elsewhere),elsewhere);
			}
			//A cloud store: its folder, with or without the first '/'.
			foreach(string link in new[] { "AtoZ/Wiki/x.pdf","/AtoZ/Wiki/x.pdf" }) {
				Assert.AreEqual("x.pdf",WikiFiles.GetName(link,new[] { "/AtoZ" }));
			}
			Assert.IsNull(WikiFiles.GetName("Other/Wiki/x.pdf",new[] { "/AtoZ" }));
		}

		private WikiExportContext MakeContext() {
			return new WikiExportContext { Folder=_folder,PagesFolder=_folder,FilesFolder=_folder };
		}

		[TestMethod]
		public void ReadOnlyCopy_TakesPicturesAndFiles_FromTheServer() {
			_files.Files["Wiki/a.png"]=new byte[] { 1,2,3 };
			_files.Files["Wiki/Plans/drill.pdf"]=Encoding.ASCII.GetBytes("%PDF-1.4");
			WikiExportContext context=MakeContext();
			string html=WikiStaticExport.ReplaceImageTokens(WikiStaticExport.ReplaceImagesWithTokens("[[img:a.png]] [[img:gone.png]]",out Dictionary<int,string> dictNames),dictNames,context);
			StringAssert.Contains(html,"_a.png\"");
			StringAssert.Contains(html,"image not available: gone.png");
			CollectionAssert.AreEqual(new[] { "gone.png" },context.Result.ListFilesMissing);
			html=WikiStaticExport.RewriteAnchors("<a href=\"wikifile:"+ROOT.Replace('\\','/')+"/Wiki/Plans/drill.pdf\">x</a><a href=\"wikifile:C:/Lists/y.txt\">y</a>",context);
			StringAssert.Contains(html,"_drill.pdf\"");
			StringAssert.Contains(html,"href=\"file:///C:/Lists/y.txt\"","outside the wiki's folder: linked, as today");
			WikiStaticExport.CopyReferencedFiles(context);
			Assert.AreEqual(2,context.Result.CountFilesCopied);
			CollectionAssert.AreEquivalent(new[] { 3,8 },Directory.GetFiles(_folder).Select(x => (int)new FileInfo(x).Length).ToList());
			//Again: nothing changed, nothing is written.
			context.Result=new WikiExportResult();
			WikiStaticExport.CopyReferencedFiles(context);
			Assert.AreEqual(0,context.Result.CountFilesCopied);
			Assert.AreEqual(2,WikiStaticExport.GetCopiedNames(context).Count,"kept by the clean-up of the copy");
		}

		///<summary>A server that doesn't answer is no missing picture: the copy says that it could not be made.</summary>
		[TestMethod]
		public void ReadOnlyCopy_WithoutAnAnswer_StopsAndSaysSo() {
			_files.Broken=(500,"internal_error");
			string text=WikiStaticExport.ReplaceImagesWithTokens("[[img:a.png]]",out Dictionary<int,string> dictNames);
			Assert.Throws<ApiException>(() => WikiStaticExport.ReplaceImageTokens(text,dictNames,MakeContext()));
		}
	}
}
