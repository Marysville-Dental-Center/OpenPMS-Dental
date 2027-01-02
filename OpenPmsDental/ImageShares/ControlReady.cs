// "Before and after, ready": the finished slider at the top of the Imaging module, with the one button that shares it (docs/specs/share-images.md, section 4). There only while something is ready or to look at.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental.ImageShares {
	///<summary>Controls are made in code, and placed by funcScale as those of the camera session: the module gives it its width, GetHeightNeeded its height.</summary>
	public sealed class ControlReady:UserControl {
		///<summary>At 96 dpi: the slider with its labels, and the line of those to look at.</summary>
		private const int HEIGHT_READY=264;
		private const int HEIGHT_LINE=36;
		private readonly IImageSharing _imageSharing;
		private readonly Func<int,int> _funcScale;
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private ComparisonPictures? _comparisonPictures;
		private BeforeAfterModel? _beforeAfterModel;
		private List<Comparison> _listToLookAt=new List<Comparison>();
		private bool _isFilling;
		private readonly ControlBeforeAfter controlBeforeAfter;
		private readonly Label labelReady;
		private readonly Label labelTitle;
		private readonly Label labelDates;
		///<summary>Every one that the button shares.</summary>
		private readonly ControlViews controlViews;
		///<summary>Who will see it: the button says only the first when they are many.</summary>
		private readonly Label labelWho;
		private readonly UI.Button butShare;
		private readonly UI.CheckBox checkTell;
		private readonly Label labelWhyNot;
		private readonly UI.Button butLookCloser;
		private readonly UI.Button butPutAway;
		private readonly Label labelMadeBy;
		private readonly Label labelToLookAt;
		private readonly UI.Button butLook;

		///<summary>The window with this before and after is asked for: those that belong together, and the one to show first.</summary>
		public event EventHandler<LookCloserEventArgs>? LookCloser;
		///<summary>Something was shared or put away: the module reads its list again.</summary>
		public event EventHandler? Saved;

		public ControlReady(IImageSharing imageSharing,Func<int,int> funcScale) {
			_imageSharing=imageSharing;
			_funcScale=funcScale;
			DoubleBuffered=true;
			BackColor=UiTheme.SurfaceRaised;
			Font=UiTheme.FontBody;
			Name="ControlReady";
			controlBeforeAfter=new ControlBeforeAfter { Name="controlBeforeAfter",BackColor=UiTheme.SurfaceRaised };
			labelReady=NewLabel("labelReady",UiTheme.FontTitle,UiTheme.Text);
			labelTitle=NewLabel("labelTitle",UiTheme.FontBody,UiTheme.Text);
			labelDates=NewLabel("labelDates",UiTheme.FontBody,UiTheme.TextSecondary);
			controlViews=new ControlViews(funcScale) { Name="controlViews",BackColor=UiTheme.SurfaceRaised };
			controlViews.ViewChosen+=(sender,idx) => {
				_comparisonPictures?.TryFailedAgain();
				_beforeAfterModel?.Select(idx);
			};
			labelWho=NewLabel("labelWho",UiTheme.FontBody,UiTheme.Text);
			labelWho.TextAlign=ContentAlignment.TopLeft;
			butShare=new UI.Button { Name="butShare",UseMnemonic=false,IsAccent=true };
			butShare.Click+=butShare_Click;
			checkTell=new UI.CheckBox { Name="checkTell",Checked=true };
			labelWhyNot=NewLabel("labelWhyNot",UiTheme.FontBody,UiTheme.TextSecondary);
			butLookCloser=new UI.Button { Name="butLookCloser",Text=Lan.g(this,"Look Closer") };
			butLookCloser.Click+=(sender,e) => {
				if(_beforeAfterModel!=null) {
					LookCloser?.Invoke(this,new LookCloserEventArgs(_beforeAfterModel.Comparisons,_beforeAfterModel.IdxShown));
				}
			};
			butPutAway=new UI.Button { Name="butPutAway",Text=Lan.g(this,"Put Away") };
			butPutAway.Click+=butPutAway_Click;
			labelMadeBy=NewLabel("labelMadeBy",UiTheme.FontBody,UiTheme.TextSecondary);
			labelMadeBy.Text=Lan.g(this,ShareTexts.MadeByItself);
			labelToLookAt=NewLabel("labelToLookAt",UiTheme.FontBody,UiTheme.Text);
			labelToLookAt.AutoEllipsis=true;
			butLook=new UI.Button { Name="butLook",Text=Lan.g(this,"Look") };
			butLook.Click+=(sender,e) => LookCloser?.Invoke(this,new LookCloserEventArgs(new List<Comparison> { _listToLookAt[0] },0));
			Controls.AddRange(new Control[] { controlBeforeAfter,labelReady,labelTitle,labelDates,controlViews,labelWho,butShare,checkTell,labelWhyNot,butLookCloser,butPutAway,labelMadeBy,labelToLookAt,butLook });
		}

		///<summary>The module's, for the parts that draw themselves by it.</summary>
		public void SetLayoutManager(LayoutManagerForms layoutManager) {
			checkTell.LayoutManager=layoutManager;
			foreach(UI.Button button in new[] { butShare,butLookCloser,butPutAway,butLook }) {
				button.LayoutManager=layoutManager;
			}
		}

		private static Label NewLabel(string name,Font font,Color color) {
			return new Label { Name=name,Font=font,ForeColor=color,UseMnemonic=false,AutoSize=false,TextAlign=ContentAlignment.MiddleLeft };
		}

		///<summary>What is there for the patient: everything of them, from which it takes what is ready. Null for nobody. The same as before changes nothing: a slider somebody moves stays where it is.</summary>
		public void SetData(BeforeAfterData? beforeAfterData,ShareRights shareRights) {
			List<Comparison> listReady=beforeAfterData==null ? new List<Comparison>() : ReadyPicker.GetReady(beforeAfterData.Comparisons,beforeAfterData.Shares);
			_listToLookAt=beforeAfterData==null ? new List<Comparison>() : ReadyPicker.GetToLookAt(beforeAfterData.Comparisons,beforeAfterData.Shares);
			bool isSame=beforeAfterData!=null && _beforeAfterModel!=null && _beforeAfterModel.Patient.Equals(beforeAfterData.Patient) && _beforeAfterModel.Readers.SequenceEqual(beforeAfterData.Readers)
				&& _beforeAfterModel.Rights.Equals(shareRights) && _beforeAfterModel.Comparisons.SequenceEqual(listReady);
			if(isSame) {
				_comparisonPictures?.TryFailedAgain();//read anew: so what did not come may come now
			}
			else {
				controlViews.Clear();
				controlBeforeAfter.Before.Image=null;
				controlBeforeAfter.After.Image=null;
				_comparisonPictures?.Dispose();
				_comparisonPictures=null;
				_beforeAfterModel=null;
				if(listReady.Count>0) {
					_beforeAfterModel=new BeforeAfterModel(new BeforeAfterData(beforeAfterData!.Patient,beforeAfterData.Readers,listReady,beforeAfterData.Shares),shareRights,_imageSharing);
					BeforeAfterModel beforeAfterModel=_beforeAfterModel;
					_beforeAfterModel.Changed+=(sender,e) => {
						if(_beforeAfterModel==beforeAfterModel) {
							Fill(isOtherView:controlBeforeAfter.Tag as Comparison!=beforeAfterModel.Shown);
						}
					};
					_comparisonPictures=new ComparisonPictures(_imageSharing);
					_comparisonPictures.Changed+=(sender,e) => Fill(isOtherView:false);
				}
			}
			Fill(isOtherView:!isSame);
		}

		///<summary>0 when there is nothing: then it takes no room from the images.</summary>
		public int GetHeightNeeded(int width) {
			return (_beforeAfterModel==null ? 0 : GetHeightReady(width))+(_listToLookAt.Count==0 ? 0 : _funcScale(HEIGHT_LINE));
		}

		///<summary>The text and the buttons; the views of a set stand at the right of them where there is room, else among them.</summary>
		private int WidthColumn => _funcScale(380);

		private int GetWidthSlider(int width) {
			int heightSlider=_funcScale(HEIGHT_READY)-2*_funcScale(UiGrid.PAD);
			int widthSlider=Math.Min(Math.Max(1,width/2),(int)(heightSlider*Math.Min(1.8,Math.Max(1,_beforeAfterModel!.Shown.AspectRatio))));
			//A little narrower where that puts the last view beside the others instead of under them.
			int count=_beforeAfterModel.Comparisons.Count;
			int widthMissing=count<2 ? 0 : controlViews.GetWidthNeeded(count)-GetWidthBeside(width,widthSlider);
			return widthMissing>0 && widthMissing<=widthSlider/8 ? widthSlider-widthMissing : widthSlider;
		}

		///<summary>What is left at the right of the buttons.</summary>
		private int GetWidthBeside(int width,int widthSlider) {
			return width-2*_funcScale(UiGrid.PAD)-widthSlider-2*_funcScale(UiGrid.BAND_GAP)-WidthColumn;
		}

		///<summary>How wide the views are beside the buttons; 0 when they stand among them.</summary>
		private int GetWidthViewsBeside(int width) {
			int widthLeft=GetWidthBeside(width,GetWidthSlider(width));
			return controlViews.GetCountInRow(widthLeft)<2 || widthLeft<1 ? 0 : widthLeft;
		}

		private int GetHeightReady(int width) {
			int height=_funcScale(HEIGHT_READY);
			int count=_beforeAfterModel!.Comparisons.Count;
			if(count<2) {
				return height;
			}
			int pad=_funcScale(UiGrid.PAD);
			int widthBeside=GetWidthViewsBeside(width);
			return widthBeside>0 ? Math.Max(height,controlViews.GetHeightNeeded(count,widthBeside)+2*pad) : height+controlViews.GetHeightNeeded(count,WidthColumn)+_funcScale(UiGrid.SIBLING_GAP);
		}

		private void Fill(bool isOtherView) {
			if(IsDisposed || Disposing) {
				return;
			}
			_isFilling=true;
			try {
				FillReady(isOtherView);
				FillToLookAt();
			}
			finally {
				_isFilling=false;
			}
			PerformLayout();
		}

		private void FillReady(bool isOtherView) {
			bool isThere=_beforeAfterModel!=null;
			foreach(Control control in new Control[] { controlBeforeAfter,labelReady,labelTitle,labelDates,butShare,butLookCloser,butPutAway,labelMadeBy }) {
				control.Visible=isThere;
			}
			if(_beforeAfterModel==null || _comparisonPictures==null) {
				controlViews.Visible=false;
				labelWho.Visible=false;
				checkTell.Visible=false;
				labelWhyNot.Visible=false;
				return;
			}
			Comparison comparison=_beforeAfterModel.Shown;
			foreach(BeforeAfterSide side in new[] { BeforeAfterSide.Before,BeforeAfterSide.After }) {
				BeforeAfterPicture beforeAfterPicture=side==BeforeAfterSide.Before ? controlBeforeAfter.Before : controlBeforeAfter.After;
				beforeAfterPicture.Image=_comparisonPictures.Get(comparison.GetSide(side));
				beforeAfterPicture.Frame=comparison.GetSide(side).Frame;
				beforeAfterPicture.Label=ShareTexts.GetLabel(comparison.GetSide(side),showsDates:true);
			}
			controlBeforeAfter.Tag=comparison;
			controlBeforeAfter.AspectRatio=comparison.AspectRatio;
			if(isOtherView) {
				controlBeforeAfter.Position=comparison.StartAt;
			}
			controlBeforeAfter.ShowChange();
			_comparisonPictures.Ask(comparison);
			foreach(Comparison comparisonOfSet in _beforeAfterModel.Comparisons) {
				_comparisonPictures.Ask(comparisonOfSet);
			}
			int countViews=_beforeAfterModel.Comparisons.Count;
			labelReady.Text=Lan.g(this,"Before and after, ready");
			labelTitle.Text=comparison.Title;
			labelDates.Text=string.Join(" "+Lan.g(this,"and")+" ",new[] { comparison.Before.DateCreated,comparison.After.DateCreated }.Where(x => x!=null).Select(x => x!.Value.ToShortDateString()).Distinct())
				+(countViews<2 ? "" : ", "+countViews.ToString(CultureInfo.CurrentCulture)+" "+Lan.g(this,"views"));
			controlViews.SetViews(_beforeAfterModel.Comparisons,_comparisonPictures,_beforeAfterModel.IdxShown);
			controlViews.Visible=countViews>1;
			bool hasPictures=_comparisonPictures.HasBoth(comparison) && _comparisonPictures.HasAll(_beforeAfterModel.ComparisonsToShare);
			labelWho.Text=ShareTexts.GetWhoSees(_beforeAfterModel.Patient,_beforeAfterModel.Readers);
			labelWho.Visible=_beforeAfterModel.Rights.CanShare;
			butShare.Visible=_beforeAfterModel.Rights.CanShare;
			butShare.Text=_beforeAfterModel.GetMainButton();
			butShare.Enabled=_beforeAfterModel.IsMainButtonEnabled && hasPictures;
			string textTell=ShareTexts.GetTell(_beforeAfterModel.Patient,_beforeAfterModel.Readers,out string whyNotTold);
			checkTell.Text=textTell;
			checkTell.Visible=textTell!="" && _beforeAfterModel.Rights.CanShare;
			labelWhyNot.Text=_comparisonPictures.Failure!="" && !hasPictures ? Lan.g(this,"The pictures can't be shown now.")+" "+_comparisonPictures.Failure
				: (_beforeAfterModel.GetWhyNot()!="" ? _beforeAfterModel.GetWhyNot() : whyNotTold);
			labelWhyNot.Visible=labelWhyNot.Text!="";
			butPutAway.Enabled=_beforeAfterModel.CanPutAway;
			butLookCloser.Enabled=!_beforeAfterModel.IsBusy;
		}

		private void FillToLookAt() {
			labelToLookAt.Visible=_listToLookAt.Count>0;
			butLook.Visible=_listToLookAt.Count>0;
			if(_listToLookAt.Count==0) {
				return;
			}
			Comparison comparison=_listToLookAt[0];
			labelToLookAt.Text=Lan.g(this,"To look at")+(_listToLookAt.Count>1 ? " ("+_listToLookAt.Count.ToString(CultureInfo.CurrentCulture)+")" : "")+": "+comparison.Title+". "+ShareTexts.GetDoubt(comparison.Doubt);
		}

		protected override void OnLayout(LayoutEventArgs e) {
			base.OnLayout(e);
			if(butLook==null || _isFilling || Width<1) {
				return;
			}
			int pad=_funcScale(UiGrid.PAD);
			int gap=_funcScale(UiGrid.SIBLING_GAP);
			int row=_funcScale(UiGrid.ROW_GAP);
			int heightButton=_funcScale(26);
			int y=pad;
			if(_beforeAfterModel!=null) {
				int heightSlider=_funcScale(HEIGHT_READY)-2*pad;
				int widthSlider=GetWidthSlider(Width);
				controlBeforeAfter.Bounds=new Rectangle(pad,pad,widthSlider,heightSlider);
				int x=controlBeforeAfter.Right+_funcScale(UiGrid.BAND_GAP);
				int width=Math.Max(1,Math.Min(Width-pad-x,_funcScale(520)));
				int widthBeside=_beforeAfterModel.Comparisons.Count>1 ? GetWidthViewsBeside(Width) : 0;
				if(widthBeside>0) {
					width=Math.Min(width,WidthColumn);//everything here ends before the views
				}
				void Place(Control control,int height,int gapAfter,int widthControl) {
					if(!IsIn(control)) {
						return;
					}
					control.Bounds=new Rectangle(x,y,Math.Min(width,widthControl),height);
					y+=height+gapAfter;
				}
				int line=labelTitle.Font.Height+_funcScale(4);
				Place(labelReady,labelReady.Font.Height+_funcScale(4),row,width);
				Place(labelTitle,line,0,width);
				Place(labelDates,line,row,width);
				if(_beforeAfterModel.Comparisons.Count>1) {
					int countViews=_beforeAfterModel.Comparisons.Count;
					if(widthBeside>0) {
						controlViews.Bounds=new Rectangle(x+WidthColumn+_funcScale(UiGrid.BAND_GAP),pad,widthBeside,controlViews.GetHeightNeeded(countViews,widthBeside));
					}
					else {
						int heightViews=controlViews.GetHeightNeeded(countViews,WidthColumn);
						Place(controlViews,heightViews,gap,WidthColumn);
					}
				}
				Place(labelWho,2*line,gap,WidthColumn);
				Place(butShare,_funcScale(28),gap,Math.Max(_funcScale(200),TextRenderer.MeasureText(butShare.Text,butShare.Font).Width+_funcScale(32)));
				Place(checkTell,_funcScale(UiGrid.CHECK_HEIGHT),gap,width);
				Place(labelWhyNot,line,row,width);
				int widthButton=_funcScale(100);
				butLookCloser.Bounds=new Rectangle(x,y,widthButton,heightButton);
				butPutAway.Bounds=new Rectangle(x+widthButton+_funcScale(UiGrid.ITEM_GAP),y,widthButton,heightButton);
				y+=heightButton+row;
				labelMadeBy.Bounds=new Rectangle(x,y,width,line);
				y=GetHeightReady(Width);
			}
			else {
				y=0;
			}
			if(_listToLookAt.Count>0) {
				int widthLook=_funcScale(75);
				int widthText=Math.Min(Width-3*pad-widthLook,TextRenderer.MeasureText(labelToLookAt.Text,labelToLookAt.Font).Width+_funcScale(12));
				labelToLookAt.Bounds=new Rectangle(pad,y+row,Math.Max(1,widthText),heightButton);
				butLook.Bounds=new Rectangle(labelToLookAt.Right+pad,y+row,widthLook,heightButton);
			}
		}

		///<summary>Whether it takes room: Visible alone is false for everything until the module shows.</summary>
		private bool IsIn(Control control) {
			if(control==butShare || control==labelWho) {
				return _beforeAfterModel!.Rights.CanShare;
			}
			if(control==checkTell) {
				return checkTell.Text!="" && _beforeAfterModel!.Rights.CanShare;
			}
			return control!=labelWhyNot || labelWhyNot.Text!="";
		}

		protected override void OnPaint(PaintEventArgs e) {
			base.OnPaint(e);
			using Pen pen=new Pen(UiTheme.Stroke);
			e.Graphics.DrawLine(pen,0,Height-1,Width,Height-1);
		}

		///<summary>A failure is said, and everything stays as it is.</summary>
		private async Task RunAsync(Func<BeforeAfterModel,Task> funcWork) {
			BeforeAfterModel? beforeAfterModel=_beforeAfterModel;
			if(beforeAfterModel==null) {
				return;
			}
			try {
				await funcWork(beforeAfterModel);
				if(!IsDisposed && !Disposing) {
					Saved?.Invoke(this,EventArgs.Empty);
				}
			}
			catch(OperationCanceledException) {
				return;//the program closes
			}
			catch(SourceChangedException ex) {
				ShareLog.Write("An image of a before and after had changed",ex,beforeAfterModel.Shown.ComparisonNum);
				if(!IsDisposed && !Disposing) {
					MsgBox.Show(ShareTexts.ImageChanged);
					Saved?.Invoke(this,EventArgs.Empty);//the module reads anew, and with it what is ready
				}
			}
			catch(Exception ex) {
				ShareLog.Write("A before and after was not shared or put away",ex,beforeAfterModel.Shown.ComparisonNum);
				if(!IsDisposed && !Disposing) {
					MsgBox.Show(ex.Message);
				}
			}
		}

		private async void butShare_Click(object? sender,EventArgs e) {
			await RunAsync(x => x.PressMainAsync(checkTell.Text!="" && checkTell.Checked,_cancellationTokenSource.Token));
		}

		private async void butPutAway_Click(object? sender,EventArgs e) {
			await RunAsync(x => x.PutAwayAsync(_cancellationTokenSource.Token));
		}

		protected override void Dispose(bool disposing) {
			if(disposing && !IsDisposed && _cancellationTokenSource!=null) {//null: the tests' scan makes controls without their constructor
				_cancellationTokenSource.Cancel();
				_cancellationTokenSource.Dispose();
				controlBeforeAfter.Before.Image=null;
				controlBeforeAfter.After.Image=null;
				controlViews.Clear();
				_comparisonPictures?.Dispose();
			}
			base.Dispose(disposing);
		}
	}

	public sealed class LookCloserEventArgs:EventArgs {
		public IReadOnlyList<Comparison> Comparisons { get; }
		public int Idx { get; }

		public LookCloserEventArgs(IReadOnlyList<Comparison> comparisons,int idx) {
			Comparisons=comparisons;
			Idx=idx;
		}
	}
}
