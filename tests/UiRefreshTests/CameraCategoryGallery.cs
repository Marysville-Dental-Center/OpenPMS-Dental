// The gallery of the camera photo category (docs/specs/imaging-camera-photo-category.md): the two windows whose text changed, Camera Settings
// and Setup > Imaging, drawn by FitGallery at 100% and 150%. OPMS_CAMCAT_GALLERY_BEFORE=1 puts the texts they had before back (the before
// pictures). Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;

namespace UiRefreshTests {
	public static class CameraCategoryGallery {
		///<summary>Set to 1: the before pictures.</summary>
		public const string VARIABLE_BEFORE="OPMS_CAMCAT_GALLERY_BEFORE";
		public static readonly string[] ArrayWindows=new string[] { "OpenPmsDental.FormCameraSettings","OpenPmsDental.UserControlImagingGeneral" };
		///<summary>Each text as it is now, and as it was before.</summary>
		private static readonly string[][] _arrayTextsAfterBefore=new string[][] {
			new string[] { "Camera photos and videos","Quick photos and videos" },
			new string[] { "Quick photos and photo mounts both go here.","Photo mounts save into their mount's category." },
			new string[] { "Camera photo category","Default Image Category for video capture" },
		};
		private const string TEXT_COMBO_AFTER="(not set: ask at the next Camera click)";
		private const string TEXT_COMBO_BEFORE="(the category selected in the module)";

		public static void Prepare(Control root,string window) {
			if(Environment.GetEnvironmentVariable(VARIABLE_BEFORE)!="1" || !ArrayWindows.Contains(window)) {
				return;
			}
			foreach(Control control in FinalSweep.Walk(root).ToList()) {
				if(control is OpenPmsDental.UI.ComboBox comboBox) {
					if(comboBox.Items.Count>0 && comboBox.Items.GetTextShowingAt(0)==TEXT_COMBO_AFTER) {
						comboBox.Items.Clear();
						comboBox.Items.Add(TEXT_COMBO_BEFORE);
						comboBox.SelectedIndex=0;
					}
					continue;
				}
				foreach(string[] arrayTexts in _arrayTextsAfterBefore) {
					if(control.Text==arrayTexts[0]) {
						control.Text=arrayTexts[1];
					}
				}
			}
		}
	}
}
