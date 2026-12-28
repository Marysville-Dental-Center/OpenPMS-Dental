// The picture of the permission Email Delete (docs/specs/openpms-api-permissions.md, 2.1): the list of permissions in Security, scrolled to Main Toolbar, without the new line and with it.
// Opt-in: OPMS_EMAIL_DELETE_GALLERY names the folder; its folders before and after are for tools\New-UiGallery.ps1. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace ODOPTSTests {
	[TestClass]
	public class EmailDeleteGallery {
		public const string VARIABLE_FOLDER="OPMS_EMAIL_DELETE_GALLERY";

		private static IEnumerable<TreeNode> All(TreeNodeCollection treeNodeCollection) {
			return treeNodeCollection.Cast<TreeNode>().SelectMany(x => new[] { x }.Concat(All(x.Nodes)));
		}

		[TestMethod]
		public void SecurityTree() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER)??"";
			if(folder=="") {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			ScratchDb.Begin();
			long userGroupNum=AccessRig.NewGroup(EnumPermType.CommlogCreate,EnumPermType.CommlogEdit,EnumPermType.EmailSend,EnumPermType.EmailMessageDelete);
			foreach(string name in new[] { "before","after" }) {
				Directory.CreateDirectory(Path.Combine(folder,name));
				AccessRig.Run(() => {
					using Form form=new Form { ClientSize=new Size(440,560),FormBorderStyle=FormBorderStyle.None,StartPosition=FormStartPosition.Manual,
						Location=new Point(-4000,0),ShowInTaskbar=false };
					UserControlSecurityTree userControlSecurityTree=new UserControlSecurityTree { Dock=DockStyle.Fill };
					form.Controls.Add(userControlSecurityTree);
					form.Show();
					userControlSecurityTree.FillTreePermissionsInitial();
					userControlSecurityTree.FillForUserGroup(userGroupNum);
					TreeView treeView=AccessRig.Get<TreeView>(userControlSecurityTree,"treePermissions");
					TreeNode treeNode=All(treeView.Nodes).Single(x => (EnumPermType)x.Tag==EnumPermType.EmailMessageDelete);
					treeView.TopNode=treeNode.Parent;
					if(name=="before") {
						treeNode.Remove();
					}
					Application.DoEvents();
					using Bitmap bitmap=new Bitmap(form.ClientSize.Width,form.ClientSize.Height);
					userControlSecurityTree.DrawToBitmap(bitmap,new Rectangle(Point.Empty,form.ClientSize));
					bitmap.Save(Path.Combine(folder,name,"security-email-delete-100.png"),ImageFormat.Png);
				});
			}
		}
	}
}
