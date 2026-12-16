// FB-4a (docs/specs/fb4-revisions.md, section 2.4): each group note's procedures listed right above it, without a window or a database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FB2Tests {
	[TestClass]
	public class ProgNotesGroupOrderTests {
		///<summary>A row: its name, its procedure (0: no procedure), and whether it is a group note.</summary>
		private class Row {
			public string Name;
			public long ProcNum;
			public bool IsGroupNote;

			public Row(string name,long procNum,bool isGroupNote) {
				Name=name;
				ProcNum=procNum;
				IsGroupNote=isGroupNote;
			}
		}

		private static List<string> Order(List<Row> listRows,params (long groupNum,long procNum)[] arrayItems) {
			List<ProcGroupItem> listProcGroupItems=arrayItems.Select(x => new ProcGroupItem { GroupNum=x.groupNum,ProcNum=x.procNum }).ToList();
			return ProgNotesGroupOrder.PutProceduresAboveGroupNotes(listRows,x => x.ProcNum,x => x.IsGroupNote,listProcGroupItems)
				.Select(x => x.Name).ToList();
		}

		[TestMethod]
		public void Procedures_RightAboveTheirGroupNote_InTheirOrder() {
			List<Row> listRows=new List<Row> {
				new Row("exam",1,false),new Row("comm log",0,false),new Row("filling",2,false),new Row("other",3,false),new Row("group",10,true),
			};
			CollectionAssert.AreEqual(new[] { "comm log","other","exam","filling","group" },Order(listRows,(10,1),(10,2)));
		}

		[TestMethod]
		public void AGroupNoteBeforeItsProcedures_TheyMoveUp() {
			List<Row> listRows=new List<Row> { new Row("group",10,true),new Row("crown",4,false),new Row("later",5,false) };
			CollectionAssert.AreEqual(new[] { "crown","group","later" },Order(listRows,(10,4)));
		}

		[TestMethod]
		public void AProcedureOfTwoGroupNotes_AboveTheNewest() {
			List<Row> listRows=new List<Row> { new Row("filling",2,false),new Row("signed",10,true),new Row("new",11,true) };
			CollectionAssert.AreEqual(new[] { "signed","filling","new" },Order(listRows,(10,2),(11,2)));
		}

		[TestMethod]
		public void HiddenRows_StayHidden_AGroupNoteNotShown_MovesNothing() {
			List<Row> listRows=new List<Row> { new Row("exam",1,false),new Row("other",3,false) };
			CollectionAssert.AreEqual(new[] { "exam","other" },Order(listRows,(10,1),(10,2)),"the group note is not in the view");
			listRows=new List<Row> { new Row("group",10,true),new Row("other",3,false) };
			CollectionAssert.AreEqual(new[] { "group","other" },Order(listRows,(10,1)),"its procedure is hidden by the view");
		}

		[TestMethod]
		public void EveryRowOnce_TwoGroupNotes() {
			List<Row> listRows=new List<Row> {
				new Row("a",1,false),new Row("b",2,false),new Row("g1",10,true),new Row("c",3,false),new Row("d",4,false),new Row("g2",11,true),new Row("e",5,false),
			};
			List<string> listOrdered=Order(listRows,(10,4),(11,1));
			CollectionAssert.AreEqual(new[] { "b","d","g1","c","a","g2","e" },listOrdered);
			Assert.AreEqual(listRows.Count,listOrdered.Distinct().Count());
		}
	}
}
