// READS-SETUP (docs/port-notes/READS-SETUP.md, "Values that the lists come without"): the box of a password or key that the OpenPMS API doesn't tell. No server, no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Reflection;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class NotShownBoxTests {
		[TestMethod]
		public void WhatIsNotTold_IsKept_UnlessItIsTypedOrTakenAway() {
			WindowRig.Run(() => {
				using TextBox textBox=new TextBox();
				NotShownBox notShownBox=new NotShownBox(textBox);
				void Press(Keys keys) => typeof(Control).GetMethod("OnKeyDown",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(textBox,new object[] { new KeyEventArgs(keys) });
				string GetState() => textBox.Text+"|"+textBox.PlaceholderText+"|"+(notShownBox.IsKept ? "kept" : "")+(notShownBox.IsTakenAway ? "taken away" : "");
				notShownBox.Fill(null);
				Assert.AreEqual("|(not shown)|kept",GetState());
				Press(Keys.Tab);
				textBox.Text="S";
				Press(Keys.Back);//corrects what is being typed
				Assert.AreEqual("S|(not shown)|",GetState());
				textBox.Text="";
				Press(Keys.Delete);
				Assert.AreEqual("|(cleared)|taken away",GetState());
				textBox.Text="sample";
				Assert.AreEqual("sample|(cleared)|",GetState());
				//Read-only: the keyboard changes nothing, a Clear button does
				textBox.ReadOnly=true;
				notShownBox.Fill(null);
				Press(Keys.Delete);
				Assert.AreEqual("|(not shown)|kept",GetState());
				notShownBox.Clear();
				Assert.AreEqual("|(cleared)|taken away",GetState());
				//Told, as from the database: an ordinary box
				textBox.ReadOnly=false;
				notShownBox.Fill("sample");
				Assert.AreEqual("sample||",GetState());
				textBox.Text="";
				Press(Keys.Delete);
				Assert.AreEqual("||",GetState());
			});
		}
	}
}
