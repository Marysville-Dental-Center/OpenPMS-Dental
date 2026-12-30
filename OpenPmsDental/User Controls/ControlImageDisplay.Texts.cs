// PII-MASK (docs/specs/private-fields-on-screens.md, section 2c): the texts of a mount and those written onto it or onto an image, as this display shows them to a user who may not see birth dates or Social
// Security numbers. Print, Export and Copy draw them whole.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Threading.Tasks;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class ControlImageDisplay {
		private PictureTextMask? _pictureTextMask;
		///<summary>What is drawn now goes to the screen. Everything else that draws makes a picture for paper, a file or the clipboard.</summary>
		private bool _isDrawnForScreen;
		private bool _isDrawnForPaper;

		private sealed class DrawingKind:IDisposable {
			private readonly Action _action;

			public DrawingKind(Action action) {
				_action=action;
			}

			public void Dispose() {
				_action();
			}
		}

		private IDisposable DrawForScreen() {
			bool isBefore=_isDrawnForScreen;
			_isDrawnForScreen=true;
			return new DrawingKind(() => _isDrawnForScreen=isBefore);
		}

		private IDisposable DrawForPaper() {
			_isDrawnForPaper=true;
			return new DrawingKind(() => _isDrawnForPaper=false);
		}

		private PictureTextMask GetTextMask() {
			if(_pictureTextMask==null || !_pictureTextMask.IsFor(PatientCur)) {
				_pictureTextMask=PictureTextMask.ForUser(PatientCur);
			}
			return _pictureTextMask;
		}

		///<summary>A text that somebody wrote onto the picture. isOnScreen: to find it where it stands.</summary>
		private string GetTextDrawn(ImageDraw imageDraw,bool isOnScreen=false) {
			string text=imageDraw.GetTextString();
			return _isDrawnForScreen || isOnScreen ? GetTextMaskFor(text).GetShown(imageDraw) : text;
		}

		///<summary>The mount's own text, before its fields are filled in.</summary>
		private string GetTextOfItem(MountItem mountItem) {
			return _isDrawnForScreen ? GetTextMaskFor(mountItem.TextShowing).GetShownWithFields(mountItem.TextShowing) : mountItem.TextShowing;
		}

		///<summary>Whose values fill the mount's text: on paper with what the OpenPMS API did not tell this user, which it answers for paper.</summary>
		private Patient GetPatientOfText(string text) {
			return _isDrawnForPaper && Patients.GetHiddenFieldNamed(text)!="" ? PatientRows.WithHiddenValues(PatientCur,HiddenValuesFor.Paper) : PatientCur;
		}

		private PictureTextMask GetTextMaskFor(string text) {
			PictureTextMask pictureTextMask=GetTextMask();
			if(pictureTextMask.IsLoadNeeded(text) && _pictureTextMaskLoading!=pictureTextMask) {
				_pictureTextMaskLoading=pictureTextMask;
				LoadTextMask(pictureTextMask);
			}
			return pictureTextMask;
		}

		///<summary>The one that is asked for, or could not be: it is not asked for at each drawing.</summary>
		private PictureTextMask? _pictureTextMaskLoading;

		private async void LoadTextMask(PictureTextMask pictureTextMask) {
			try {
				await Task.Run(() => pictureTextMask.Load());
				if(!IsDisposed && pictureTextMask==_pictureTextMask) {
					panelMain.Invalidate();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				Logger.WriteLine("The texts of a picture stay without their digits: "+ex.GetType().Name,"Imaging");
			}
		}
	}
}
