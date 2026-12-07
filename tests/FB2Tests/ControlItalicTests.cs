// FB-2a.5 fix: Edit Claim's status box in italic while a typed payment is pending, and back (OpenPmsDental.UI.ControlItalic). Closing the
// window after discarding the payment threw "Parameter is not valid": the box was given back a font it had read from its parent, and the parent's
// font had been replaced and disposed meanwhile. No database and nothing on the desktop: the controls are made on an STA thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Drawing;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;

namespace FB2Tests {
	[TestClass]
	public class ControlItalicTests {
		///<summary>The crash: the box showed its parent's font, the parent's font was replaced and disposed while the italic was shown; going back
		///now shows the parent's current font and it is valid.</summary>
		[TestMethod]
		public void Set_ParentFontReplacedAndDisposed_GoesBackToParentsCurrentFont() {
			StaRunner.Run(() => {
				using Panel panel=new Panel();
				using Font fontFirst=new Font(FontFamily.GenericSansSerif,9f);
				using Font fontSecond=new Font(FontFamily.GenericSansSerif,10f);
				panel.Font=fontFirst;
				System.Windows.Forms.ComboBox comboBox=new System.Windows.Forms.ComboBox();
				panel.Controls.Add(comboBox);
				panel.CreateControl();
				using ControlItalic controlItalic=new ControlItalic(comboBox);
				controlItalic.Set(true);
				Assert.IsTrue(comboBox.Font.Italic);
				Assert.AreEqual(9f,comboBox.Font.Size);
				panel.Font=fontSecond;
				fontFirst.Dispose();
				controlItalic.Set(false);
				Assert.AreSame(fontSecond,comboBox.Font,"The box shows its parent's current font again.");
				Assert.IsTrue(comboBox.Font.GetHeight()>0,"The font shown is valid.");
			});
		}

		///<summary>A box with its own font gets a regular copy of the italic back; the italic made here is disposed once it is no longer shown, and
		///setting the same style twice changes nothing.</summary>
		[TestMethod]
		public void Set_OwnFont_GoesBackToRegularOfSameSize() {
			StaRunner.Run(() => {
				using Panel panel=new Panel();
				using Font fontOwn=new Font(FontFamily.GenericSansSerif,11f,FontStyle.Bold);
				System.Windows.Forms.ComboBox comboBox=new System.Windows.Forms.ComboBox();
				comboBox.Font=fontOwn;
				panel.Controls.Add(comboBox);
				panel.CreateControl();
				using ControlItalic controlItalic=new ControlItalic(comboBox);
				controlItalic.Set(true);
				Font fontItalic=comboBox.Font;
				controlItalic.Set(true);
				Assert.AreSame(fontItalic,comboBox.Font,"Italic twice keeps the same font.");
				Assert.AreEqual(FontStyle.Bold|FontStyle.Italic,fontItalic.Style);
				controlItalic.Set(false);
				Assert.AreEqual(FontStyle.Bold,comboBox.Font.Style);
				Assert.AreEqual(11f,comboBox.Font.Size);
				Assert.IsTrue(comboBox.Font.GetHeight()>0,"The font shown is valid.");
				Assert.ThrowsExactly<System.ArgumentException>(() => fontItalic.GetHeight(),"The italic made here is disposed.");
			});
		}
	}
}
