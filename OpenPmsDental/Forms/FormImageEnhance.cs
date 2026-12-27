using System;
using System.Drawing;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>The Imaging module's Enhance window (imaging design section 2, IMG-P3b): a small tool window beside the module, owned by the main
	///window, that follows the module's selection (a mount item or a single image), with the Enhance controls (ControlImageEnhance, which the
	///image viewer's side bar uses too, IMG-VIEW2) and Close. The module's Enhance button and the A key open it. Controls are made in code (no
	///designer file).</summary>
	public class FormImageEnhance:FormODBase {
		#region Fields - Private
		private ControlImageEnhance controlImageEnhance;
		#endregion Fields - Private

		#region Constructor
		public FormImageEnhance() {
			BuildControls();
			InitializeLayoutManager();
			Lan.F(this);
			SetTarget(null);
		}
		#endregion Constructor

		#region Methods - Public
		///<summary>The image this window changes: the selected image of controlImageDisplay (a mount item or a single image), or none. Called
		///whenever the module's selection may have changed; nothing happens when the image is the same.</summary>
		public void SetTarget(ControlImageDisplay controlImageDisplay){
			int idx=-1;
			if(controlImageDisplay!=null && !controlImageDisplay.IsDisposed && !controlImageDisplay.IsLoadingPictures){//the module calls again when the picture is there
				idx=controlImageDisplay.GetSelectedImageIdx();
			}
			controlImageEnhance.SetTarget(controlImageDisplay,idx);
		}

		///<summary>The module's windowing slider saved a new window for the image (ControlImages.windowingSlider_ScrollComplete).</summary>
		public void SyncWindowFromImage(){
			controlImageEnhance.SyncWindowFromImage();
		}

		///<summary>Ctrl+Z (isRedo false) or Ctrl+Y on the image this window shows.</summary>
		public void UndoRedo(bool isRedo){
			controlImageEnhance.UndoRedo(isRedo);
		}
		#endregion Methods - Public

		#region Methods - Event Handlers
		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}

		protected override void OnFormClosing(FormClosingEventArgs e) {
			controlImageEnhance.FlushPending();
			base.OnFormClosing(e);
		}
		#endregion Methods - Event Handlers

		#region Methods - Private
		///<summary>The Enhance controls fill the window as they had it, with Close at the right of their bottom row (ControlImageEnhance.AddCloseButton),
		///on the UI-12 grid.</summary>
		private void BuildControls(){
			SuspendLayout();
			controlImageEnhance=new ControlImageEnhance { Location=new Point(0,0),Name="controlImageEnhance",
				Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			controlImageEnhance.AddCloseButton(butClose_Click);
			Controls.Add(controlImageEnhance);
			ClientSize=controlImageEnhance.Size;
			Name="FormImageEnhance";
			Text="Enhance";
			ShowIcon=false;
			ShowInTaskbar=false;
			MinimizeBox=false;
			MaximizeBox=false;
			StartPosition=FormStartPosition.Manual;
			ResumeLayout(false);
		}
		#endregion Methods - Private
	}
}
