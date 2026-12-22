// BUGS-SETUP: the wiki bugs (8, 9, 16 and 18) of docs/specs/api-setup-lists-2.md, section 9, on this run's scratch database (ScratchDb) with made-up
// pages and lists.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class WikiBugTests {
		private string _suffix="";
		private List<string> _listListNames=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			_suffix=Guid.NewGuid().ToString("N").Substring(0,8);
			_listListNames=new List<string>();
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ScratchDb.SkipReason!=null) {
				return;
			}
			DataCore.NonQ("DELETE FROM wikipage WHERE PageTitle LIKE '%"+_suffix+"%'");
			DataCore.NonQ("DELETE FROM wikipagehist WHERE PageTitle LIKE '%"+_suffix+"%'");
			foreach(string listName in _listListNames) {
				DataCore.NonQ("DROP TABLE IF EXISTS wikilist_"+listName);
				DataCore.NonQ("DELETE FROM wikilistheaderwidth WHERE ListName='"+listName+"'");
				DataCore.NonQ("DELETE FROM wikilisthist WHERE ListName='"+listName+"'");
			}
			WikiListHeaderWidths.RefreshCache();
		}

		private WikiPage InsertPage(string title,string content,DateTime dateTimeSaved,bool isDeleted=false) {
			WikiPage wikiPage=new WikiPage { UserNum=1,PageTitle=title+_suffix,KeyWords="",PageContent=content,PageContentPlainText=content,DateTimeSaved=dateTimeSaved,
				IsDeleted=isDeleted };
			OpenPmsDentalBusiness.Crud.WikiPageCrud.Insert(wikiPage);
			//The insert always stores the present time.
			DataCore.NonQ("UPDATE wikipage SET DateTimeSaved="+POut.DateT(dateTimeSaved)+" WHERE WikiPageNum="+POut.Long(wikiPage.WikiPageNum));
			return wikiPage;
		}

		#region Pages
		[TestMethod]
		public void PageSavedUnderAnArchivedTitle_HasTodaysDate() {
			WikiPage wikiPageArchived=InsertPage("Archived ","old",new DateTime(2020,1,2),isDeleted:true);
			WikiPage wikiPage=new WikiPage { UserNum=1,PageTitle=wikiPageArchived.PageTitle,KeyWords="",PageContent="new" };
			WikiPages.InsertAndArchive(wikiPage);
			WikiPage wikiPageDb=WikiPages.GetByTitle(wikiPage.PageTitle);
			Assert.AreEqual(wikiPageArchived.WikiPageNum,wikiPageDb.WikiPageNum);
			Assert.AreEqual("new",wikiPageDb.PageContent);
			Assert.IsTrue(wikiPageDb.DateTimeSaved>DateTime.Now.AddDays(-1),wikiPageDb.DateTimeSaved.ToString());
		}

		[TestMethod]
		public void NewPageUnderATitleUsedMeanwhile_IsWrittenAndTheOtherKeptInTheHistory() {
			WikiPage wikiPageOther=InsertPage("Same ","a colleague's",new DateTime(2026,1,2));
			WikiPages.InsertAndArchive(new WikiPage { UserNum=1,PageTitle=wikiPageOther.PageTitle,KeyWords="",PageContent="mine" });
			Assert.AreEqual("mine",WikiPages.GetByTitle(wikiPageOther.PageTitle).PageContent);
			Assert.AreEqual("a colleague's",WikiPages.GetLatestHistByTitle(wikiPageOther.PageTitle).PageContent);
		}

		[TestMethod]
		public void PageRenamed_KeepsAColleaguesLaterEdit() {
			WikiPage wikiPage=InsertPage("Before ","loaded",new DateTime(2026,1,2));
			DataCore.NonQ("UPDATE wikipage SET PageContent='edited later' WHERE WikiPageNum="+POut.Long(wikiPage.WikiPageNum));
			WikiPages.Rename(wikiPage,"After "+_suffix);
			WikiPage wikiPageDb=WikiPages.GetByTitle("After "+_suffix);
			Assert.AreEqual("edited later",wikiPageDb.PageContent);
			Assert.AreEqual(wikiPage.WikiPageNum,wikiPageDb.WikiPageNum);
		}

		[TestMethod]
		public void PageMadeFromABrokenLink_ThatLinkOnlyIsSetInThePageAsItIsNow() {
			WikiPage wikiPage=InsertPage("Links ","a [[0]] b [[0]] c",new DateTime(2026,1,2));
			WikiPage wikiPageNew=InsertPage("Target ","x",new DateTime(2026,1,3));
			DataCore.NonQ("UPDATE wikipage SET PageContent='a [[0]] b [[0]] c, edited later' WHERE WikiPageNum="+POut.Long(wikiPage.WikiPageNum));
			Assert.IsTrue(WikiPages.UpdateBrokenLink(wikiPage.WikiPageNum,wikiPage.PageContent,"INVALID WIKIPAGE LINK 2",wikiPageNew.PageTitle));
			string content=WikiPages.GetOne(wikiPage.WikiPageNum).PageContent;
			Assert.AreEqual("a [[0]] b [["+wikiPageNew.WikiPageNum+"]] c, edited later",content);
			Assert.IsFalse(WikiPages.UpdateBrokenLink(wikiPage.WikiPageNum,wikiPage.PageContent,"INVALID WIKIPAGE LINK 1",wikiPageNew.PageTitle),
				"The page's links changed since it was shown.");
			Assert.AreEqual(content,WikiPages.GetOne(wikiPage.WikiPageNum).PageContent);
		}

		[TestMethod]
		public void MissingPagesMade_LinkBackToTheSavedPage() {
			string titleA="Missing A "+_suffix;
			List<WikiPage> listWikiPages=WikiPages.InsertMissingPages(new List<string> { titleA,titleA.ToUpper(),"Missing B "+_suffix },1);
			Assert.AreEqual(2,listWikiPages.Count,"A title linked twice is made once.");
			WikiPage wikiPage=new WikiPage { UserNum=1,PageTitle="Linking "+_suffix,KeyWords="",PageContent="x" };
			WikiPages.InsertAndArchive(wikiPage);
			WikiPages.AddLinkBack(listWikiPages,wikiPage.WikiPageNum);
			StringAssert.StartsWith(WikiPages.GetByTitle(titleA).PageContent,"[["+wikiPage.WikiPageNum+"]]\r\n<h1>"+titleA+"</h1>");
			Assert.IsTrue(wikiPage.WikiPageNum>0);
		}
		#endregion Pages

		#region Lists
		private string CreateList(string name) {
			string listName=name+_suffix;
			_listListNames.Add(listName);
			WikiLists.CreateNewWikiList(listName);
			return listName;
		}

		[TestMethod]
		public void ListNameWithAnUnderscore_IsFoundBesideOneThatLooksLikeIt() {
			string listName=CreateList("a_b");
			string listNameLike=CreateList("axb");
			Assert.IsTrue(WikiLists.CheckExists(listName));
			Assert.IsTrue(WikiLists.CheckExists(listNameLike));
			Assert.IsFalse(WikiLists.CheckExists("a_c"+_suffix));
			DataCore.NonQ("DROP TABLE wikilist_"+listName);
			Assert.IsFalse(WikiLists.CheckExists(listName),"The other one is not it.");
		}

		[TestMethod]
		public void ListReverted_ItsPickListsAndHiddenColumnsComeBack() {
			string listName=CreateList("stock");
			WikiLists.AddColumn(listName);
			List<WikiListHeaderWidth> listHeaders=WikiListHeaderWidths.GetForListNoCache(listName);
			listHeaders[1].ColName="Size";
			listHeaders[1].PickList="Small\r\nLarge";
			listHeaders[1].IsHidden=true;
			WikiListHeaderWidths.UpdateNamesAndWidths(listName,listHeaders);
			DataCore.NonQ("INSERT INTO wikilist_"+listName+" (Size) VALUES ('Small')");
			WikiListHist wikiListHist=WikiListHists.GenerateFromName(listName,1);
			WikiListHists.Insert(wikiListHist);
			listHeaders[1].PickList="Other";
			listHeaders[1].IsHidden=false;
			WikiListHeaderWidths.UpdateNamesAndWidths(listName,listHeaders);
			WikiListHists.RevertFrom(WikiListHists.SelectOne(wikiListHist.WikiListHistNum),1);
			WikiListHeaderWidth wikiListHeaderWidth=WikiListHeaderWidths.GetForListNoCache(listName)[1];
			Assert.AreEqual("Size",wikiListHeaderWidth.ColName);
			Assert.AreEqual("Small\r\nLarge",wikiListHeaderWidth.PickList);
			Assert.IsTrue(wikiListHeaderWidth.IsHidden);
			Assert.AreEqual("Small",WikiLists.GetByName(listName).Rows[0]["Size"].ToString());
		}

		[TestMethod]
		public void ListRevertedToARevisionOfAnOlderVersion_KeepsTodaysPickLists() {
			string listName=CreateList("old");
			WikiLists.AddColumn(listName);
			WikiListHist wikiListHist=WikiListHists.GenerateFromName(listName,1);
			//As an older version recorded it: without the columns' marks.
			wikiListHist.ListContent=System.Text.RegularExpressions.Regex.Replace(wikiListHist.ListContent," msprop:(?:PickList|IsHidden)=\"[^\"]*\"","");
			Assert.IsFalse(wikiListHist.ListContent.Contains("msprop:PickList"));
			List<WikiListHeaderWidth> listHeaders=WikiListHeaderWidths.GetForListNoCache(listName);
			listHeaders[1].PickList="One\r\nTwo";
			WikiListHeaderWidths.UpdateNamesAndWidths(listName,listHeaders);
			WikiListHists.RevertFrom(wikiListHist,1);
			Assert.AreEqual("One\r\nTwo",WikiListHeaderWidths.GetForListNoCache(listName)[1].PickList);
		}

		[TestMethod]
		public void ListRevertedToATimeItHadNoPickList_HasNone() {
			string listName=CreateList("nomarks");
			WikiLists.AddColumn(listName);
			WikiListHist wikiListHist=WikiListHists.GenerateFromName(listName,1);
			List<WikiListHeaderWidth> listHeaders=WikiListHeaderWidths.GetForListNoCache(listName);
			listHeaders[1].PickList="One\r\nTwo";
			listHeaders[1].IsHidden=true;
			WikiListHeaderWidths.UpdateNamesAndWidths(listName,listHeaders);
			WikiListHists.RevertFrom(wikiListHist,1);
			WikiListHeaderWidth wikiListHeaderWidth=WikiListHeaderWidths.GetForListNoCache(listName)[1];
			Assert.AreEqual("",wikiListHeaderWidth.PickList??"");
			Assert.IsFalse(wikiListHeaderWidth.IsHidden);
		}

		[TestMethod]
		public void ListRevertedToARevisionThatCannotBeRead_IsLeftAsItIs() {
			string listName=CreateList("broken");
			WikiLists.AddItem(listName);
			WikiListHist wikiListHist=WikiListHists.GenerateFromName(listName,1);
			wikiListHist.ListContent=wikiListHist.ListContent.Substring(0,wikiListHist.ListContent.Length/2);
			bool isThrown=false;
			try {
				WikiListHists.RevertFrom(wikiListHist,1);
			}
			catch(Exception) {//the window says it
				isThrown=true;
			}
			Assert.IsTrue(isThrown);
			Assert.AreEqual(1,WikiLists.GetByName(listName).Rows.Count);
		}

		[TestMethod]
		public void ColumnAddedOnAnotherComputer_TheListStillOpens() {
			string listName=CreateList("shared");
			//As another computer adds it: this one's cache of the headers does not know the column.
			DataCore.NonQ("ALTER TABLE wikilist_"+listName+" ADD COLUMN Extra TEXT NOT NULL");
			DataCore.NonQ("INSERT INTO wikilistheaderwidth (ListName,ColName,ColWidth,PickList,IsHidden) VALUES ('"+listName+"','Extra',90,'',0)");
			WikiListHist wikiListHist=WikiListHists.GenerateFromName(listName,1);
			StringAssert.EndsWith(wikiListHist.ListHeaders,"Extra,90");
		}

		[TestMethod]
		public void ListRenamed_TheRowsAreCompared() {
			string listName=CreateList("from");
			string listNameNew="to"+_suffix;
			_listListNames.Add(listNameNew);
			WikiLists.AddColumn(listName);
			DataCore.NonQ("INSERT INTO wikilist_"+listName+" (Column1) VALUES ('one'),('two')");
			WikiLists.Rename(listName,listNameNew);
			DataTable table=WikiLists.GetByName(listNameNew);
			Assert.AreEqual(2,table.Rows.Count);
			DataTable tableOther=table.Copy();
			Assert.IsTrue(WikiLists.HasSameRows(table,tableOther));
			tableOther.Rows[1]["Column1"]="changed";
			Assert.IsFalse(WikiLists.HasSameRows(table,tableOther));
			tableOther=table.Copy();
			tableOther.Rows[1][0]=99;
			Assert.IsFalse(WikiLists.HasSameRows(table,tableOther),"A row with another key.");
		}
		#endregion Lists
	}
}
