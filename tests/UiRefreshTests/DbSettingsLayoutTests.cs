// The connection settings tool's window at 150%: its address boxes are as high as the buttons in their rows. The box for the office CA's file stayed as high as at 100%, too low for its text.
// Built and scaled off screen; no file, database or network. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class DbSettingsLayoutTests {
		[TestMethod]
		public void TheAddressBoxes_GrowWithTheWindow() {
			StaRunner.Run(() => {
				Assembly assembly=WindowBuilder.LoadFromBuildFolder("OpenPmsDentalDbSettings","OpenPmsDentalDbSettings");
				using Form form=(Form)Activator.CreateInstance(assembly.GetType("OpenPmsDentalDbSettings.FormDbSettings",throwOnError:true)!,new object?[] { "",null,null })!;
				Control Get(string name) => (Control)form.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!;
				Control textCaFile=Get("_textCaFile");
				Control textApiAddress=Get("_textApiAddress");
				Control butCaGroupPolicy=Get("_butCaGroupPolicy");
				Assert.AreEqual(butCaGroupPolicy.Height,textCaFile.Height,"at 100%");
				int heightBefore=textCaFile.Height;
				form.Scale(new SizeF(1.5F,1.5F));
				Assert.IsTrue(textCaFile.Height>=heightBefore*1.35,"the office CA's file at 150%: "+heightBefore+", then "+textCaFile.Height);//without its border, which does not grow
				Assert.AreEqual(textCaFile.Height,textApiAddress.Height,"the server's address at 150%");
			});
		}
	}
}
