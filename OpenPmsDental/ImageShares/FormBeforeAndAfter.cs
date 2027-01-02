// The window Before and After (docs/specs/share-images.md, section 5): the slider as the patient will see it, and one button to share it. What it shows and sends is BeforeAfterModel's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental.ImageShares {
	///<summary>Controls are made in code (no designer file). The right column is placed again after each change, as not all of it is there at once.</summary>
	public sealed class FormBeforeAndAfter:FormODBase {
		private const int WIDTH_COLUMN=300;
		private const double TURN=0.1;
		private const double ZOOM=1.01;
		///<summary>The shapes of the frame to choose from; the last one is any, by its corners.</summary>
		private static readonly (string text,double aspectRatio)[] _arrayShapes={ ("4:3",4/3d),("1:1",1),("3:4",3/4d),("16:9",16/9d) };
		private readonly BeforeAfterModel _beforeAfterModel;
		private readonly ComparisonPictures _comparisonPictures;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private ControlBeforeAfter controlBeforeAfter=null!;
		private Label labelStatus=null!;
		private Label labelTitle=null!;
		private Label labelWho=null!;
		private Label labelSince=null!;
		private Label labelWhyNot=null!;
		private ControlViews controlViews=null!;
		///<summary>Of the save that is on its way, as long as it can still be stopped.</summary>
		private CancellationTokenSource? _cancellationTokenSourceSave;
		///<summary>Somebody closed the window while a save was on its way.</summary>
		private bool _isCloseWanted;
		private UI.ComboBox comboShape=null!;
		private UI.Button butUndo=null!;
		private UI.CheckBox checkTell=null!;
		private UI.Button butMain=null!;
		private UI.Button butStop=null!;
		private UI.Button butPutAway=null!;
		private UI.Button butAdjust=null!;
		private UI.Button butMatch=null!;
		private UI.GroupBox groupAdjust=null!;
		private TextBox textTitle=null!;
		private TextBox textLabelBefore=null!;
		private TextBox textLabelAfter=null!;
		private TextBox textCaption=null!;
		private UI.CheckBox checkDates=null!;
		private UI.CheckBox checkBeside=null!;
		private RadioButton radioBefore=null!;
		private RadioButton radioAfter=null!;
		private RadioButton radioBoth=null!;
		private UI.Button butSaveOnly=null!;
		private readonly HashSet<Control> _hashSetShown=new HashSet<Control>();
		private bool _isFilling;
		private bool _isAdjusting;
		///<summary>At 96 dpi.</summary>
		private int _heightAdjust;
		///<summary>The view whose line was put to its beginning.</summary>
		private (long docNumBefore,long docNumAfter) _viewBegun;

		public FormBeforeAndAfter(BeforeAfterModel beforeAfterModel,IImageSharing imageSharing) {
			_beforeAfterModel=beforeAfterModel;
			_comparisonPictures=new ComparisonPictures(imageSharing);
			_comparisonPictures.Changed+=(sender,e) => FillAll();
			BuildControls();
			InitializeLayoutManager();
			Lan.F(this);
			Text=Lan.g(this,"Before and After")+" - "+beforeAfterModel.Patient.Name;
			_beforeAfterModel.Changed+=(sender,e) => FillAll();
			Load+=(sender,e) => FillAll();
			Resize+=(sender,e) => PlaceColumn();
		}

		///<summary>True when something was shared, kept or ended: whoever opened the window reads the list again.</summary>
		public bool IsSaved { get; private set; }

		#region Filling
		public void FillAll() {
			if(IsDisposed || Disposing) {
				return;
			}
			if(_beforeAfterModel.IsEmpty) {
				Close();
				return;
			}
			_isFilling=true;
			try {
				FillPictures();
				FillColumn();
			}
			finally {
				_isFilling=false;
			}
			PlaceColumn();
			_comparisonPictures.Ask(_beforeAfterModel.Shown);
			foreach(Comparison comparison in _beforeAfterModel.Comparisons) {//one press shares them all: so all are seen
				_comparisonPictures.Ask(comparison);
			}
		}

		private void FillPictures() {
			Comparison comparison=_beforeAfterModel.Shown;
			foreach(BeforeAfterSide side in new[] { BeforeAfterSide.Before,BeforeAfterSide.After }) {
				BeforeAfterPicture beforeAfterPicture=side==BeforeAfterSide.Before ? controlBeforeAfter.Before : controlBeforeAfter.After;
				ComparisonSide comparisonSide=comparison.GetSide(side);
				beforeAfterPicture.Image=_comparisonPictures.Get(comparisonSide);
				beforeAfterPicture.Frame=comparisonSide.Frame;
				beforeAfterPicture.Label=ShareTexts.GetLabel(comparisonSide,comparison.ShowsDates);
				beforeAfterPicture.Marks=_beforeAfterModel.GetMarks(side).ToList();
			}
			controlBeforeAfter.AspectRatio=comparison.AspectRatio;
			controlBeforeAfter.View=_beforeAfterModel.IsMarking ? BeforeAfterView.Points : (_isAdjusting && checkBeside.Checked ? BeforeAfterView.Beside : BeforeAfterView.Slider);
			controlBeforeAfter.Moving=_isAdjusting && !_beforeAfterModel.IsMarking ? _beforeAfterModel.Moving : (MovingPart?)null;
			if(_viewBegun!=(comparison.Before.DocNum,comparison.After.DocNum)) {
				_viewBegun=(comparison.Before.DocNum,comparison.After.DocNum);
				controlBeforeAfter.Position=comparison.StartAt;
			}
			controlBeforeAfter.ShowChange();
			bool isLoading=!_comparisonPictures.HasBoth(comparison);
			labelStatus.Text=isLoading && _comparisonPictures.Failure!="" ? Lan.g(this,"The pictures can't be shown now.")+" "+_comparisonPictures.Failure : (isLoading ? Lan.g(this,"Loading the two pictures...") : _beforeAfterModel.GetStatus());
			butMatch.Text=_beforeAfterModel.IsMarking ? Lan.g(this,"Cancel") : Lan.g(this,"Match Two Points");
			SetShown(butMatch,_beforeAfterModel.IsMarking || (!comparison.IsSure && comparison.LinedUpBy==ComparisonLinedUpBy.Server) || _isAdjusting);
			butMatch.Enabled=!_beforeAfterModel.IsBusy && !isLoading;
		}

		private string GetLoadingText() {
			return _comparisonPictures.Failure!="" ? Lan.g(this,"Not every view can be shown now, so they can't be shared together.")+" "+_comparisonPictures.Failure : Lan.g(this,"Loading the other views...");
		}

		private void FillColumn() {
			Comparison comparison=_beforeAfterModel.Shown;
			SharedImage? sharedImage=_beforeAfterModel.GetShared(comparison);
			bool isBusy=_beforeAfterModel.IsBusy;
			controlViews.SetViews(_beforeAfterModel.Comparisons,_comparisonPictures,_beforeAfterModel.IdxShown);
			SetShown(controlViews,_beforeAfterModel.Comparisons.Count>1);
			labelTitle.Text=comparison.Title;
			labelWho.Text=ShareTexts.GetWhoSees(_beforeAfterModel.Patient,_beforeAfterModel.Readers);
			bool isShared=_beforeAfterModel.IsShared;
			string textTell=ShareTexts.GetTell(_beforeAfterModel.Patient,_beforeAfterModel.Readers,out string whyNotTold);
			if(textTell!="") {
				checkTell.Text=textTell;
			}
			SetShown(checkTell,textTell!="" && !isShared && _beforeAfterModel.Rights.CanShare);
			bool hasAll=_comparisonPictures.HasBoth(comparison) && _comparisonPictures.HasAll(_beforeAfterModel.ComparisonsToShare);
			labelWhyNot.Text=_beforeAfterModel.GetWhyNot()!="" ? _beforeAfterModel.GetWhyNot() : (!hasAll && _comparisonPictures.HasBoth(comparison) ? GetLoadingText() : whyNotTold);
			SetShown(labelWhyNot,labelWhyNot.Text!="" && !isShared);
			butMain.Text=_beforeAfterModel.GetMainButton();
			SetShown(butMain,!isShared);
			butMain.Enabled=_beforeAfterModel.IsMainButtonEnabled && hasAll;
			labelSince.Text=sharedImage==null ? "" : ShareTexts.GetSince(sharedImage);
			SetShown(labelSince,sharedImage!=null);
			butStop.Text=_beforeAfterModel.GetStopButton();
			SetShown(butStop,sharedImage!=null);
			butStop.Enabled=!isBusy && _beforeAfterModel.Rights.CanStop;
			butPutAway.Text=_beforeAfterModel.GetPutAwayButton();
			SetShown(butPutAway,comparison.ComparisonNum!=0 && sharedImage==null);
			butPutAway.Enabled=_beforeAfterModel.CanPutAway;
			SetShown(butAdjust,_beforeAfterModel.Rights.CanMake || _beforeAfterModel.Rights.CanShare);
			butAdjust.Text=_isAdjusting ? Lan.g(this,"Close Adjust") : Lan.g(this,"Adjust");
			SetShown(groupAdjust,_isAdjusting && _hashSetShown.Contains(butAdjust));
			groupAdjust.Enabled=!isBusy && !_beforeAfterModel.IsMarking;
			SetText(textTitle,comparison.Title);
			SetText(textLabelBefore,comparison.Before.Label);
			SetText(textLabelAfter,comparison.After.Label);
			SetText(textCaption,comparison.Caption);
			checkDates.Checked=comparison.ShowsDates;
			radioBefore.Checked=_beforeAfterModel.Moving==MovingPart.Before;
			radioAfter.Checked=_beforeAfterModel.Moving==MovingPart.After;
			radioBoth.Checked=_beforeAfterModel.Moving==MovingPart.Both;
			int idxShape=Array.FindIndex(_arrayShapes,x => Math.Abs(x.aspectRatio-comparison.AspectRatio)<0.005);
			comboShape.SelectedIndex=controlBeforeAfter.IsShapeFree || idxShape<0 ? _arrayShapes.Length : idxShape;
			butUndo.Enabled=_beforeAfterModel.CanUndo;
			SetShown(butSaveOnly,_beforeAfterModel.Rights.CanShare);
			butSaveOnly.Enabled=_beforeAfterModel.IsChanged || comparison.ComparisonNum==0;
		}

		///<summary>Never while somebody types in it.</summary>
		private static void SetText(TextBox textBox,string text) {
			if(!textBox.Focused && textBox.Text!=text) {
				textBox.Text=text;
			}
		}

		///<summary>The right column from the top down, without gaps for what is not there.</summary>
		public void PlaceColumn() {
			if(PanelClient==null || butMain==null) {
				return;
			}
			int pad=LayoutManager.Scale(UiGrid.PAD);
			int width=LayoutManager.Scale(WIDTH_COLUMN);
			int x=PanelClient.ClientSize.Width-pad-width;
			int y=pad;
			void Place(Control control,int height,int gap) {
				if(!_hashSetShown.Contains(control)) {
					return;
				}
				LayoutManager.Move(control,new Rectangle(x,y,width,height));
				y+=height+LayoutManager.Scale(gap);
			}
			_hashSetShown.Add(labelTitle);
			_hashSetShown.Add(labelWho);
			Place(labelTitle,GetHeight(labelTitle,width),UiGrid.ROW_GAP);
			Place(controlViews,controlViews.GetHeightNeeded(_beforeAfterModel.Comparisons.Count,width),UiGrid.SIBLING_GAP);
			Place(labelWho,GetHeight(labelWho,width),UiGrid.SIBLING_GAP);
			Place(checkTell,LayoutManager.Scale(UiGrid.CHECK_HEIGHT),UiGrid.SIBLING_GAP);
			Place(labelWhyNot,GetHeight(labelWhyNot,width),UiGrid.SIBLING_GAP);
			Place(butMain,LayoutManager.Scale(28),UiGrid.SIBLING_GAP);
			Place(labelSince,GetHeight(labelSince,width),UiGrid.SIBLING_GAP);
			Place(butStop,LayoutManager.Scale(26),UiGrid.SIBLING_GAP);
			int half=(width-LayoutManager.Scale(UiGrid.ITEM_GAP))/2;
			int heightButton=LayoutManager.Scale(26);
			LayoutManager.Move(butAdjust,new Rectangle(x,y,_hashSetShown.Contains(butPutAway) ? half : width,heightButton));
			LayoutManager.Move(butPutAway,new Rectangle(x+width-half,y,half,heightButton));
			y+=heightButton+LayoutManager.Scale(UiGrid.SIBLING_GAP);
			LayoutManager.Move(groupAdjust,new Rectangle(x,y,width,LayoutManager.Scale(_heightAdjust)));
		}

		///<summary>Its own record of what shows: Visible is false for every control until the window is on the screen.</summary>
		private void SetShown(Control control,bool isShown) {
			control.Visible=isShown;
			if(isShown) {
				_hashSetShown.Add(control);
			}
			else {
				_hashSetShown.Remove(control);
			}
		}

		private static int GetHeight(Label label,int width) {
			return TextRenderer.MeasureText(label.Text,label.Font,new Size(width,0),TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix).Height+2;
		}
		#endregion

		#region Events
		///<summary>For tests: what is said to the person, in place of a box.</summary>
		public Action<string>? ActionSay { get; set; }

		private void Say(string text) {
			if(ActionSay!=null) {
				ActionSay(text);
				return;
			}
			MsgBox.Show(text);
		}

		///<summary>Every button whose work the server does. A failure is said, and everything stays as it is.</summary>
		private async Task RunAsync(Func<CancellationToken,Task> funcWork,bool isSave,bool isSharing=false) {
			if(isSave && _cancellationTokenSourceSave!=null) {
				return;//the first press is on its way
			}
			using CancellationTokenSource cancellationTokenSource=CancellationTokenSource.CreateLinkedTokenSource(_cancellationTokenSource.Token);
			if(isSave) {
				_cancellationTokenSourceSave=cancellationTokenSource;
			}
			string text="";
			bool isDone=false;
			try {
				await funcWork(cancellationTokenSource.Token);
				IsSaved|=isSave;
				isDone=true;
			}
			catch(OperationCanceledException) {//the window was closed, or its closing stopped the save before it was sent
				isDone=true;
				isSharing=false;
			}
			catch(SourceChangedException ex) {
				ShareLog.Write("An image of a before and after had changed",ex,_beforeAfterModel.Shown.ComparisonNum);
				text=ShareTexts.ImageChanged;
			}
			catch(Exception ex) {
				ShareLog.Write(isSave ? "A before and after was not saved" : "A before and after was not lined up",ex,_beforeAfterModel.Shown.ComparisonNum);
				text=ex.Message;
			}
			if(isSave) {
				_cancellationTokenSourceSave=null;
			}
			if(IsDisposed || Disposing) {
				return;
			}
			bool isCloseWanted=_isCloseWanted;
			_isCloseWanted=false;
			if(isCloseWanted && isDone && !isSharing) {
				Close();
				return;
			}
			if(isCloseWanted && isDone) {
				text=ShareTexts.SharedAlready;//the window stays, with the button that ends it
			}
			if(text!="") {
				Say(text);
			}
		}

		private async void butMain_Click(object? sender,EventArgs e) {
			TakeTexts();
			await RunAsync(x => _beforeAfterModel.PressMainAsync(_hashSetShown.Contains(checkTell) && checkTell.Checked,x),isSave:true,isSharing:_beforeAfterModel.Rights.CanShare);
		}

		private async void butStop_Click(object? sender,EventArgs e) {
			await RunAsync(x => _beforeAfterModel.StopAsync(x),isSave:true);
		}

		private async void butPutAway_Click(object? sender,EventArgs e) {
			if(_beforeAfterModel.Shown.State==ComparisonState.Made && !MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this before and after? The two images stay.")) {
				return;
			}
			await RunAsync(x => _beforeAfterModel.PutAwayAsync(x),isSave:true);
		}

		private async void butSaveOnly_Click(object? sender,EventArgs e) {
			TakeTexts();
			await RunAsync(x => _beforeAfterModel.SaveWithoutSharingAsync(x),isSave:true);
		}

		private async void butReset_Click(object? sender,EventArgs e) {
			controlBeforeAfter.IsShapeFree=false;
			await RunAsync(x => _beforeAfterModel.ResetAsync(x),isSave:false);
		}

		private async void controlBeforeAfter_PointMarked(object? sender,PointMarkedEventArgs e) {
			await RunAsync(x => _beforeAfterModel.MarkAsync(e.Side,e.X,e.Y,x),isSave:false);
		}

		private void butMatch_Click(object? sender,EventArgs e) {
			if(_beforeAfterModel.IsMarking) {
				_beforeAfterModel.CancelMarking();
				return;
			}
			_beforeAfterModel.StartMarking();
		}

		private void butAdjust_Click(object? sender,EventArgs e) {
			TakeTexts();
			_isAdjusting=!_isAdjusting;
			FillAll();
		}

		private void controlViews_ViewChosen(object? sender,int idx) {
			TakeTexts();
			_comparisonPictures.TryFailedAgain();
			_beforeAfterModel.Select(idx);
		}

		private void comboShape_SelectionChangeCommitted(object? sender,EventArgs e) {
			int idx=comboShape.SelectedIndex;
			controlBeforeAfter.IsShapeFree=idx>=_arrayShapes.Length;
			_beforeAfterModel.SetMoving(MovingPart.Both);
			if(idx>=0 && idx<_arrayShapes.Length) {
				_beforeAfterModel.SetShape(_arrayShapes[idx].aspectRatio);
			}
		}

		///<summary>What is typed becomes the before and after's when the field is left, and before anything is sent.</summary>
		private void TakeTexts() {
			if(_isFilling || !_isAdjusting) {
				return;
			}
			if(textTitle.Text.Trim()!="") {
				_beforeAfterModel.SetTitle(textTitle.Text);
			}
			_beforeAfterModel.SetLabel(BeforeAfterSide.Before,textLabelBefore.Text);
			_beforeAfterModel.SetLabel(BeforeAfterSide.After,textLabelAfter.Text);
			_beforeAfterModel.SetCaption(textCaption.Text);
		}

		protected override void OnFormClosing(FormClosingEventArgs e) {
			if(_cancellationTokenSourceSave!=null && e.CloseReason==CloseReason.UserClosing) {
				//Nobody closes it in the belief that nothing was shared: what was not sent yet is stopped, and else it is said.
				_isCloseWanted=true;
				_cancellationTokenSourceSave.Cancel();
				e.Cancel=true;
				base.OnFormClosing(e);
				return;
			}
			TakeTexts();
			if(!_beforeAfterModel.IsEmpty && _beforeAfterModel.IsChanged && e.CloseReason==CloseReason.UserClosing
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Your changes are not saved. Close the window all the same?"))
			{
				e.Cancel=true;
			}
			base.OnFormClosing(e);
		}

		protected override bool ProcessDialogKey(Keys keyData) {
			return ShareKeys.IsEnterBesideAButton(this,keyData) || base.ProcessDialogKey(keyData);
		}

		protected override void Dispose(bool disposing) {
			if(disposing && !IsDisposed && _cancellationTokenSource!=null) {//null: the tests' scan makes windows without their constructor
				_cancellationTokenSource.Cancel();
				_cancellationTokenSource.Dispose();
				controlBeforeAfter.Before.Image=null;
				controlBeforeAfter.After.Image=null;
				controlViews?.Clear();
				_comparisonPictures.Dispose();
			}
			base.Dispose(disposing);
		}
		#endregion

		#region Controls
		private UI.Button AddButton(Control parent,string name,string text,Rectangle bounds,EventHandler eventHandler,AnchorStyles anchorStyles=AnchorStyles.Top|AnchorStyles.Left) {
			UI.Button button=new UI.Button { Name=name,Text=text,Bounds=bounds,Anchor=anchorStyles };
			button.Click+=eventHandler;
			parent.Controls.Add(button);
			return button;
		}

		private TextBox AddText(Control parent,string name,Rectangle bounds,int max,bool isMultiline=false) {
			TextBox textBox=new TextBox { Name=name,Multiline=isMultiline,AcceptsReturn=isMultiline,Bounds=bounds,MaxLength=max,ScrollBars=isMultiline ? ScrollBars.Vertical : ScrollBars.None };
			textBox.Leave+=(sender,e) => TakeTexts();
			parent.Controls.Add(textBox);
			return textBox;
		}

		private static Label AddLabel(Control parent,string name,string text,Rectangle bounds,ContentAlignment contentAlignment=ContentAlignment.TopLeft) {
			Label label=new Label { Name=name,Text=text,Bounds=bounds,TextAlign=contentAlignment,UseMnemonic=false };
			parent.Controls.Add(label);
			return label;
		}

		private void BuildControls() {
			SuspendLayout();
			const int width=1080;
			const int height=720;
			const int pad=UiGrid.PAD;
			const int xColumn=width-pad-WIDTH_COLUMN;
			const AnchorStyles right=AnchorStyles.Top|AnchorStyles.Right;
			int yStatus=height-pad-36;
			controlBeforeAfter=new ControlBeforeAfter { Name="controlBeforeAfter",Bounds=new Rectangle(pad,pad,xColumn-2*pad,yStatus-2*pad),TabIndex=0,
				Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right };
			controlBeforeAfter.PointMarked+=controlBeforeAfter_PointMarked;
			controlBeforeAfter.FrameDragged+=(sender,e) => _beforeAfterModel.Move(e.U,e.V);
			controlBeforeAfter.ZoomTurned+=(sender,e) => _beforeAfterModel.Zoom(e>0 ? ZOOM*ZOOM : 1/(ZOOM*ZOOM));
			controlBeforeAfter.FrameCut+=(sender,e) => _beforeAfterModel.Reframe(e.U,e.V,e.Factor,e.AspectRatio);
			controlBeforeAfter.DragEnded+=(sender,e) => _beforeAfterModel.EndStep();
			Controls.Add(controlBeforeAfter);
			butMatch=AddButton(this,"butMatch","Match Two Points",new Rectangle(xColumn-pad-130,yStatus,130,26),butMatch_Click,AnchorStyles.Bottom|AnchorStyles.Right);
			labelStatus=AddLabel(this,"labelStatus","",new Rectangle(pad,yStatus,butMatch.Left-2*pad,36));
			labelStatus.Anchor=AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
			int y=pad;
			labelTitle=AddLabel(this,"labelTitle","",new Rectangle(xColumn,y,WIDTH_COLUMN,20));
			labelTitle.Font=UiTheme.FontTitle;
			y+=24;
			controlViews=new ControlViews(x => LayoutManager.Scale(x)) { Name="controlViews",Bounds=new Rectangle(xColumn,y,WIDTH_COLUMN,UiGrid.FIELD_HEIGHT),Anchor=right };
			controlViews.ViewChosen+=controlViews_ViewChosen;
			Controls.Add(controlViews);
			y+=31;
			labelWho=AddLabel(this,"labelWho","",new Rectangle(xColumn,y,WIDTH_COLUMN,34));
			y+=42;
			checkTell=new UI.CheckBox { Name="checkTell",Text="Tell them by e-mail",Checked=true,Bounds=new Rectangle(xColumn,y,WIDTH_COLUMN,UiGrid.CHECK_HEIGHT),Anchor=right };
			Controls.Add(checkTell);
			y+=26;
			labelWhyNot=AddLabel(this,"labelWhyNot","",new Rectangle(xColumn,y,WIDTH_COLUMN,34));
			labelWhyNot.ForeColor=UiTheme.TextSecondary;
			y+=42;
			butMain=AddButton(this,"butMain","Share",new Rectangle(xColumn,y,WIDTH_COLUMN,28),butMain_Click,right);
			AcceptButton=butMain;
			butMain.UseMnemonic=false;
			y+=36;
			labelSince=AddLabel(this,"labelSince","",new Rectangle(xColumn,y,WIDTH_COLUMN,34));
			y+=38;
			butStop=AddButton(this,"butStop","Stop Sharing",new Rectangle(xColumn,y,WIDTH_COLUMN,26),butStop_Click,right);
			y+=34;
			int half=(WIDTH_COLUMN-UiGrid.ITEM_GAP)/2;
			butAdjust=AddButton(this,"butAdjust","Adjust",new Rectangle(xColumn,y,half,26),butAdjust_Click,right);
			butPutAway=AddButton(this,"butPutAway","Put Away",new Rectangle(xColumn+WIDTH_COLUMN-half,y,half,26),butPutAway_Click,right);
			y+=34;
			foreach(Label label in new[] { labelTitle,labelWho,labelWhyNot,labelSince }) {
				label.Anchor=right;
			}
			BuildAdjust(new Point(xColumn,y));
			ClientSize=new Size(width,height);
			Name="FormBeforeAndAfter";
			Text="Before and After";
			StartPosition=FormStartPosition.CenterScreen;
			ResumeLayout(false);
		}

		private RadioButton AddRadio(string name,string text,Rectangle bounds,MovingPart movingPart) {
			RadioButton radioButton=new RadioButton { Name=name,Text=text,Bounds=bounds };
			radioButton.Click+=(sender,e) => _beforeAfterModel.SetMoving(movingPart);
			groupAdjust.Controls.Add(radioButton);
			return radioButton;
		}

		private void AddHold(string name,string text,Rectangle bounds,Action actionStep) {
			HoldButton.Attach(AddButton(groupAdjust,name,text,bounds,(sender,e) => { }),actionStep,_beforeAfterModel.EndStep);
		}

		private void BuildAdjust(Point location) {
			const int inner=WIDTH_COLUMN-2*UiGrid.PAD;
			const int third=(inner-2*UiGrid.ITEM_GAP)/3;
			const int half=(inner-UiGrid.ITEM_GAP)/2;
			const int x=UiGrid.PAD;
			groupAdjust=new UI.GroupBox { Name="groupAdjust",Text="Adjust",Location=location,Anchor=AnchorStyles.Top|AnchorStyles.Right };
			int y=20;
			AddLabel(groupAdjust,"labelTitleCaption","Title for the patient",new Rectangle(x,y,inner,16));
			textTitle=AddText(groupAdjust,"textTitle",new Rectangle(x,y+18,inner,UiGrid.FIELD_HEIGHT),ShareTexts.TitleMax);
			y+=46;
			AddLabel(groupAdjust,"labelLabelBefore","Left",new Rectangle(x,y,half,16));
			AddLabel(groupAdjust,"labelLabelAfter","Right",new Rectangle(x+inner-half,y,half,16));
			textLabelBefore=AddText(groupAdjust,"textLabelBefore",new Rectangle(x,y+18,half,UiGrid.FIELD_HEIGHT),ShareTexts.LabelMax);
			textLabelAfter=AddText(groupAdjust,"textLabelAfter",new Rectangle(x+inner-half,y+18,half,UiGrid.FIELD_HEIGHT),ShareTexts.LabelMax);
			y+=46;
			checkDates=new UI.CheckBox { Name="checkDates",Text="Show the dates",Bounds=new Rectangle(x,y,inner,UiGrid.CHECK_HEIGHT) };
			checkDates.CheckedChanged+=(sender,e) => {
				if(!_isFilling) {
					_beforeAfterModel.SetShowsDates(checkDates.Checked);
				}
			};
			groupAdjust.Controls.Add(checkDates);
			y+=24;
			AddLabel(groupAdjust,"labelCaption","Words for the patient (optional)",new Rectangle(x,y,inner,16));
			textCaption=AddText(groupAdjust,"textCaption",new Rectangle(x,y+18,inner,54),ShareTexts.CaptionMax,isMultiline:true);
			y+=84;
			AddLabel(groupAdjust,"labelMove","Move with the mouse or the arrow keys:",new Rectangle(x,y,inner,16));
			y+=18;
			Rectangle GetThird(int column,int yRow,int heightRow=26) {
				return new Rectangle(x+column*(third+UiGrid.ITEM_GAP),yRow,third,heightRow);
			}
			radioBefore=AddRadio("radioBefore","Left",GetThird(0,y,UiGrid.CHECK_HEIGHT),MovingPart.Before);
			radioAfter=AddRadio("radioAfter","Right",GetThird(1,y,UiGrid.CHECK_HEIGHT),MovingPart.After);
			radioBoth=AddRadio("radioBoth","The frame",GetThird(2,y,UiGrid.CHECK_HEIGHT),MovingPart.Both);
			y+=24;
			AddHold("butLarger","Larger",GetThird(0,y),() => _beforeAfterModel.Zoom(ZOOM));
			AddHold("butTurnLeft","Turn Left",GetThird(1,y),() => _beforeAfterModel.Turn(-TURN));
			AddButton(groupAdjust,"butFlip","Flip",GetThird(2,y),(sender,e) => _beforeAfterModel.Flip());
			y+=26+UiGrid.ROW_GAP;
			AddHold("butSmaller","Smaller",GetThird(0,y),() => _beforeAfterModel.Zoom(1/ZOOM));
			AddHold("butTurnRight","Turn Right",GetThird(1,y),() => _beforeAfterModel.Turn(TURN));
			AddButton(groupAdjust,"butSwap","Swap",GetThird(2,y),(sender,e) => _beforeAfterModel.Swap());
			y+=26+UiGrid.ROW_GAP;
			Label labelShape=AddLabel(groupAdjust,"labelShape","Shape",new Rectangle(x,y,40,UiGrid.FIELD_HEIGHT),ContentAlignment.MiddleLeft);
			comboShape=new UI.ComboBox { Name="comboShape",Bounds=new Rectangle(labelShape.Right+UiGrid.LABEL_GAP,y,third-4,UiGrid.FIELD_HEIGHT) };
			foreach((string text,double aspectRatio) in _arrayShapes) {
				comboShape.Items.Add(text);
			}
			comboShape.Items.Add(Lan.g(this,"Free"));
			comboShape.SelectionChangeCommitted+=comboShape_SelectionChangeCommitted;
			groupAdjust.Controls.Add(comboShape);
			checkBeside=new UI.CheckBox { Name="checkBeside",Text="Beside each other",Bounds=new Rectangle(x+inner-130,y+3,130,UiGrid.CHECK_HEIGHT) };
			checkBeside.CheckedChanged+=(sender,e) => {
				if(!_isFilling) {
					FillAll();
				}
			};
			groupAdjust.Controls.Add(checkBeside);
			y+=UiGrid.PITCH+UiGrid.ROW_GAP;
			butUndo=AddButton(groupAdjust,"butUndo","Undo",GetThird(0,y),(sender,e) => _beforeAfterModel.Undo());
			AddButton(groupAdjust,"butReset","Reset",GetThird(1,y),butReset_Click);
			butSaveOnly=AddButton(groupAdjust,"butSaveOnly","Only Save",GetThird(2,y),butSaveOnly_Click);
			y+=26+UiGrid.PAD;
			_heightAdjust=y;
			groupAdjust.Size=new Size(WIDTH_COLUMN,y);
			Controls.Add(groupAdjust);
		}
		#endregion
	}
}
