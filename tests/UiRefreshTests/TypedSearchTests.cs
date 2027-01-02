// TYPED-IN-LISTS: letters typed on a combo box, closed and open, are searched together. Each letter jumped by itself: "lat" went to L, then to A, then to T, and another allergy than Latex was stored.
// No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using ComboBox=OpenPmsDental.UI.ComboBox;

namespace UiRefreshTests {
	[TestClass]
	public class TypedSearchTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly string[] _arrayItems={ "Anesthetic","Aspirin","Codeine","Latex","Local anesthetic","Tetracycline","2 tablets","25 mg" };

		private sealed class Clock:TimeProvider {
			public TimeSpan Now;
			public override long TimestampFrequency => TimeSpan.TicksPerSecond;
			public override long GetTimestamp() => Now.Ticks;
		}

		///<summary>What is selected after each key. "|" is a pause, n the 2 of the number pad, f F5.</summary>
		private static string Type(bool isOpen,string keys,int indexSelected=-1) {
			List<string> listSelected=new List<string>();
			Scan.StaRunner.Run(() => {
				Clock clock=new Clock();
				using ComboBox comboBox=new ComboBox();
				using FormComboPicker formComboPicker=new FormComboPicker { ListStrings=_arrayItems.ToList(),ListAbbrevs=_arrayItems.ToList() };
				List<int> listIndicesOpen=(List<int>)typeof(FormComboPicker).GetField("_listSelectedIndices",FLAGS)!.GetValue(formComboPicker)!;
				_arrayItems.ToList().ForEach(x => comboBox.Items.Add(x));
				if(indexSelected>=0) {
					comboBox.SetSelected(indexSelected);
					listIndicesOpen.Add(indexSelected);
				}
				object box=isOpen ? (object)formComboPicker : comboBox;
				((TypedSearch)box.GetType().GetField("_typedSearch",FLAGS)!.GetValue(box)!).TimeProvider=clock;
				foreach(char key in keys) {
					if(key=='|') {
						clock.Now+=TimeSpan.FromSeconds(2);
						continue;
					}
					KeyEventArgs keyEventArgs=new KeyEventArgs(key=='^' ? Keys.Up : key=='v' ? Keys.Down : key=='f' ? Keys.F5 : key=='n' ? Keys.NumPad2 : (Keys)key);
					if(isOpen) {
						typeof(FormComboPicker).GetMethod("FormComboPicker_KeyDown",FLAGS)!.Invoke(formComboPicker,new object[] { formComboPicker,keyEventArgs });
					}
					else {
						typeof(ComboBox).GetMethod("OnKeyDown",FLAGS)!.Invoke(comboBox,new object[] { keyEventArgs });
					}
					clock.Now+=TimeSpan.FromMilliseconds(300);
					int index=isOpen ? listIndicesOpen.DefaultIfEmpty(-1).First() : comboBox.SelectedIndex;
					listSelected.Add(index==-1 ? "-" : _arrayItems[index]);
				}
			});
			return string.Join(", ",listSelected);
		}

		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Typed_IsSearchedTogether_AndBeginsAnewAfterAPause(bool isOpen) {
			Assert.AreEqual("Latex, Latex, Latex",Type(isOpen,"LAT"));
			Assert.AreEqual("Latex, Local anesthetic",Type(isOpen,"LO"));
			Assert.AreEqual("Latex, Latex, Latex",Type(isOpen,"LXT"),"a letter that finds nothing with the others is not looked for alone, nor is the next");
			Assert.AreEqual("Latex, Tetracycline",Type(isOpen,"L|T"));
			Assert.AreEqual("Latex, Latex, Latex",Type(isOpen,"LAT",indexSelected:0));
			Assert.AreEqual("Latex, Local anesthetic, Local anesthetic, Local anesthetic, Local anesthetic, Local anesthetic, Local anesthetic",Type(isOpen,"LOCAL A"));
			Assert.AreEqual("Tetracycline, Tetracycline",Type(isOpen,"TE",indexSelected:5),"what is selected already can be the one");
		}

		///<summary>As it was: the same letter goes on to the next, round the list; the keys that are no letters.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void TheSameLetter_Digits_Arrows_AndFKeys_AsBefore(bool isOpen) {
			Assert.AreEqual("Anesthetic, Aspirin, Anesthetic",Type(isOpen,"AAA"));
			Assert.AreEqual("Anesthetic, Aspirin, Anesthetic",Type(isOpen,"A|A|A"));
			Assert.AreEqual("2 tablets, 25 mg, 2 tablets",Type(isOpen,"nnn"),"the number pad");
			Assert.AreEqual("2 tablets, 25 mg",Type(isOpen,"n5"));
			Assert.AreEqual("Latex, Local anesthetic, Latex, Latex",Type(isOpen,"Lv^f"));
			Assert.AreEqual("-",Type(isOpen," "));
		}
	}
}
