// CRM-2: the Picture window (docs/specs/crm.md, 14.6): a picture of a text, read from the OpenPMS API (getCommTextMedia: JPEG, PNG or GIF, at most
// 16 MB, checked before it is shown) and shown from memory, scaled to fit an ordinary resizable window, its text's time and who in the title; Previous
// and Next for a text with several pictures. Never written to a file; the bytes are dropped when the window closes. For a contact linked to a chart,
// Save to the chart's images (14.18, answer 4) puts it in the chart's images through the program (CrmUi.FuncSavePictureToChart).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmCrmTextPicture:FrmODBase {
		private const double Pad=8;
		private const double ButtonHeight=24;
		private readonly CrmUi _crmUi;
		private readonly CommText _commText;
		private readonly long? _patNumChart;
		private readonly List<CommTextMediaItem> _listMedia;
		private readonly byte[]? _arrayPreloaded;
		private int _index;
		private ApiMedia? _apiMedia;

		///<summary>patNumChart: the contact's linked chart (Save offered), or null. arrayPreloaded: the gallery's picture, shown without reading.</summary>
		public FrmCrmTextPicture(CrmUi crmUi,CommText commText,long? patNumChart,byte[]? arrayPreloaded=null) {
			_crmUi=crmUi;
			_commText=commText;
			_patNumChart=patNumChart;
			_listMedia=(commText.Media??new List<CommTextMediaItem>()).OrderBy(x => x.MediaIndex).ToList();
			_arrayPreloaded=arrayPreloaded;
			InitializeComponent();
			Load+=FrmCrmTextPicture_Load;
			FormClosing+=(sender,e) => {
				_apiMedia=null;//the picture is never kept
				pictureBox.image.Source=null;
			};
			PreviewKeyDown+=FrmCrmTextPicture_PreviewKeyDown;
		}

		private async void FrmCrmTextPicture_Load(object? sender,EventArgs e) {
			Lang.F(this);
			//At most 800 by 600, never larger than the screen's working area (14.14).
			Width=Math.Min(Width,SystemParameters.WorkArea.Width);
			Height=Math.Min(Height,SystemParameters.WorkArea.Height);
			Text="Picture - "+CrmTextRows.Who(_commText,_crmUi.FuncUserName)+", "+CommFormat.DateTimeText(_commText.DateTime,_crmUi.Session.TimeZone);
			labelProblem.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelSaved.ColorText=UiTheme.GetColorWpf(EnumUiColor.Success);
			foreach(KeyValuePair<long,string> keyValuePair in _crmUi.ListImageCategories) {
				comboCategory.Items.Add(keyValuePair.Value,keyValuePair.Key);
			}
			if(comboCategory.Items.Count>0) {
				comboCategory.SelectedIndex=0;
			}
			await ShowIndexAsync(0);
		}

		private bool CanSave {
			get {
				return _patNumChart>0 && _crmUi.FuncSavePictureToChart!=null && comboCategory.Items.Count>0;
			}
		}

		private async System.Threading.Tasks.Task ShowIndexAsync(int index) {
			if(_listMedia.Count==0) {
				ShowProblem("This text has no picture listed.");
				return;
			}
			_index=Math.Max(0,Math.Min(_listMedia.Count-1,index));
			labelIndex.Text="Picture "+(_index+1).ToString(CultureInfo.CurrentCulture)+" of "+_listMedia.Count.ToString(CultureInfo.CurrentCulture);
			labelSaved.Text="";
			ApiMedia apiMedia;
			if(_arrayPreloaded!=null) {
				apiMedia=new ApiMedia(200,"image/png",_arrayPreloaded);
			}
			else {
				try {
					long textNum=_commText.TextNum;
					int mediaIndex=_listMedia[_index].MediaIndex;
					apiMedia=await CrmUi.RunAsync(this,() => _crmUi.Client.GetTextMedia(textNum,mediaIndex));
				}
				catch(ApiException ex) {
					ShowProblem(CrmUi.GetMessage(ex));
					return;
				}
			}
			string problem=CommTextPicture.CheckReceived(apiMedia.MediaType,apiMedia.Bytes);
			if(problem!="") {
				ShowProblem(problem);
				return;
			}
			try {
				BitmapImage bitmapImage=new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption=BitmapCacheOption.OnLoad;
				bitmapImage.CreateOptions=BitmapCreateOptions.IgnoreColorProfile;
				bitmapImage.StreamSource=new MemoryStream(apiMedia.Bytes,writable:false);
				bitmapImage.EndInit();
				pictureBox.image.Source=bitmapImage;
			}
			catch(Exception ex) when(ex is NotSupportedException || ex is IOException || ex is ArgumentException || ex is InvalidOperationException) {
				ShowProblem("Open PMS cannot show this picture (its type is not one it can read).");
				return;
			}
			_apiMedia=apiMedia;
			labelProblem.Text="";
			LayOut();
		}

		private void ShowProblem(string problem) {
			_apiMedia=null;
			pictureBox.image.Source=null;
			labelProblem.Text=problem;
			LayOut();
		}

		private void LayOut() {
			double width=gridRoot.ActualWidth>0 ? gridRoot.ActualWidth : Width;
			double height=gridRoot.ActualHeight>0 ? gridRoot.ActualHeight : Height;
			if(double.IsNaN(width) || double.IsNaN(height) || width<=0 || height<=0) {
				return;
			}
			double yRow=height-Pad-ButtonHeight;
			labelProblem.Visible=labelProblem.Text!="";
			pictureBox.Visible=!labelProblem.Visible;
			Place(pictureBox,Pad,Pad,width-Pad*2,Math.Max(0,yRow-Pad*2));
			Place(labelProblem,Pad,Pad,width-Pad*2,46);
			bool isSeveral=_listMedia.Count>1;
			butPrevious.Visible=isSeveral;
			labelIndex.Visible=isSeveral;
			butNext.Visible=isSeveral;
			butPrevious.IsEnabled=_index>0;
			butNext.IsEnabled=_index<_listMedia.Count-1;
			double x=Pad;
			if(isSeveral) {
				Place(butPrevious,x,yRow,butPrevious.Width,ButtonHeight);
				x+=butPrevious.Width+6;
				Place(labelIndex,x,yRow,labelIndex.Width,ButtonHeight);
				x+=labelIndex.Width+6;
				Place(butNext,x,yRow,butNext.Width,ButtonHeight);
				x+=butNext.Width+Pad*2;
			}
			bool canSave=CanSave;
			labelCategory.Visible=canSave;
			comboCategory.Visible=canSave;
			butSave.Visible=canSave;
			butSave.IsEnabled=_apiMedia!=null && _crmUi.Session.CanWrite;
			labelSaved.Visible=canSave && labelSaved.Text!="";
			if(canSave) {
				Place(labelCategory,x,yRow,labelCategory.Width,23);
				x+=labelCategory.Width+6;
				Place(comboCategory,x,yRow,comboCategory.Width,23);
				x+=comboCategory.Width+Pad;
				Place(butSave,x,yRow,butSave.Width,ButtonHeight);
				x+=butSave.Width+Pad;
				Place(labelSaved,x,yRow,Math.Max(0,Math.Min(labelSaved.Width,width-Pad-butClose.Width-Pad-x)),ButtonHeight);
			}
		}

		private static void Place(FrameworkElement frameworkElement,double x,double y,double width,double height) {
			frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
			frameworkElement.VerticalAlignment=VerticalAlignment.Top;
			frameworkElement.Margin=new Thickness(x,y,0,0);
			frameworkElement.Width=Math.Max(0,width);
			frameworkElement.Height=Math.Max(0,height);
		}

		private void gridRoot_SizeChanged(object sender,SizeChangedEventArgs e) {
			LayOut();
		}

		private async void butPrevious_Click(object? sender,EventArgs e) {
			await ShowIndexAsync(_index-1);
		}

		private async void butNext_Click(object? sender,EventArgs e) {
			await ShowIndexAsync(_index+1);
		}

		///<summary>Save to the chart's images (14.18, answer 4): through the program's own images, in the category chosen; the API is not involved.</summary>
		private async void butSave_Click(object? sender,EventArgs e) {
			ApiMedia? apiMedia=_apiMedia;
			Func<long,long,byte[],string,string>? funcSave=_crmUi.FuncSavePictureToChart;
			if(apiMedia==null || funcSave==null || !(_patNumChart>0) || comboCategory.SelectedIndex<0) {
				return;
			}
			long patNum=_patNumChart!.Value;
			long defNum=comboCategory.GetSelected<long>();
			string problem;
			try {
				problem=await CrmUi.RunAsync(this,() => funcSave(patNum,defNum,apiMedia.Bytes,apiMedia.MediaType));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is ApplicationException) {
				problem="Open PMS could not save the picture: "+ex.Message;
			}
			if(problem!="") {
				MsgBox.Show(problem);
				return;
			}
			labelSaved.Text="Saved";
			LayOut();
		}

		private void FrmCrmTextPicture_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.Visible && butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,EventArgs.Empty);
			}
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,EventArgs.Empty);
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
