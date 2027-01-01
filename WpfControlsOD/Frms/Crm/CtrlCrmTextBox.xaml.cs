// CRM-2: the Send a text band (docs/specs/crm.md, 14.3), at the top of the contact window's History and above the patient's Communication window's
// timeline: the title row (to and from, the From combo with several texting lines, the templates), the box (Ctrl+Enter sends) with Send text and
// Picture... beside it, and the last row (the hint, or the band's message or the quiet hours; the counter; Asked not to be texted? at its end, with
// its box in place under the band). A picture has a row between the two, its room taken from the box. A reason a text cannot go takes the place of the
// box. The box is five or six lines high at the window's smallest size and grows with the window (GetBandHeight); the band's height does not change
// with its state, so nothing below it moves. The logic is in OpenPmsDentalBusiness.Api.Comm (CrmTextBand, CrmTextDraft,
// CommTextLength, CrmTextSendResult, CommTextPicture); every call runs off the UI thread. The words, the number and the picture are never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDental {
	///<summary>Whom the band texts: a contact (ContactNum), or a patient with no linked contact (PatNum). Phone: the number shown ("To ...").</summary>
	public sealed class CrmTextTarget {
		public long? ContactNum { get; set; }
		public long? PatNum { get; set; }
		public string? Phone { get; set; }
		public long? ClinicNum { get; set; }
		///<summary>The linked chart (Open chart beside the Text OK reason; templates filled for it).</summary>
		public long? ChartPatNum { get; set; }
		public bool IsNoCallerId { get; set; }
		///<summary>The contact replied STOP (Asked not to be texted? is then not offered).</summary>
		public bool IsOptedOut { get; set; }
	}

	public partial class CtrlCrmTextBox:UserControl {
		private const double Pad=8;
		private const double FieldHeight=23;
		private const double Pitch=27;
		private const double ButtonHeight=24;
		///<summary>Between the band's rows from the box down, and between the buttons beside the box.</summary>
		private const double RowGap=4;
		private const double ReasonHeight=42;
		private const int LinesBoxTight=5;
		private const int LinesBoxSmallest=6;
		private const int LinesBoxMost=12;
		///<summary>What the list under the band has at least before the box takes a sixth line.</summary>
		private const double HeightListAtLeast=170;
		///<summary>The room that the box and the list share from which on the box grows, by a quarter of what is more.</summary>
		private const double HeightSharedGrows=400;
		private CrmUi? _crmUi;
		private CrmTextTarget _crmTextTarget=new CrmTextTarget();
		private readonly CrmTextDraft _crmTextDraft=new CrmTextDraft();
		private CommSendCheck? _commSendCheck;
		private string _quietHours="";
		private string? _codeRefusedAtSend;
		///<summary>The server's words of that refusal.</summary>
		private string _titleRefusedAtSend="";
		private bool _isQuietRefusedAtSend;
		private bool _isSending;
		private bool _isOptOutOpen;
		private bool _isSettingText;
		private string _message="";
		private bool _isMessageProblem;
		private string _pictureProblem="";
		private CrmTextBandState _crmTextBandState=new CrmTextBandState { Kind=CrmTextBandKind.Absent };
		private List<CommLine> _listLinesText=new List<CommLine>();

		///<summary>A text was sent (201): the window shows it at once in the History and reads the texts again soon (14.9).</summary>
		public event EventHandler<CommText>? TextSent;
		///<summary>An opt-out was recorded: the window reads the contact again (its STOP label).</summary>
		public event EventHandler? OptOutRecorded;
		///<summary>The band's height changed (the opt-out box opened or closed): the window lays out again.</summary>
		public event EventHandler? HeightChanged;

		public CtrlCrmTextBox() {
			InitializeComponent();
			textMessage.TextChanged+=TextMessage_TextChanged;
			textMessage.PreviewKeyDown+=TextMessage_PreviewKeyDown;
			textOptOutHow.PreviewKeyDown+=TextOptOutHow_PreviewKeyDown;
			SizeChanged+=(sender,e) => LayOutBand();
		}

		#region Setting up
		///<summary>Sets the band up for a contact or patient. Nothing is read in the gallery (crmUi.IsPreview).</summary>
		public void Initialize(CrmUi crmUi,CrmTextTarget crmTextTarget) {
			_crmUi=crmUi;
			_crmTextTarget=crmTextTarget;
			labelTitle.IsBold=true;
			foreach(WpfControls.UI.Label label in new[] { labelHint,labelOptOutRule,labelPicture }) {
				label.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			}
			labelReason.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			foreach(WpfControls.UI.LinkLabel linkLabel in new[] { linkOpenChart,linkOptOut }) {
				linkLabel.ColorBack=UiTheme.GetColorWpf(EnumUiColor.Surface);
			}
			labelHint.ToolTip=CommFormat.TextHintTip;
			labelOptOutRule.Text=CommFormat.TextAskedNotToBeTextedRule;
			butSend.ToolTipText="Sends the text (Ctrl+Enter in the box).";
			FillLines(crmUi.LinesLastRead);
			FillTemplates(crmUi.IsPreview ? crmUi.GetTemplatesCached() : new List<WorkflowTemplate>());
			Decide();
		}

		///<summary>The contact or patient changed (the Communication window's combo, or the contact read again): the draft is kept.</summary>
		public void SetTarget(CrmTextTarget crmTextTarget) {
			bool isOther=crmTextTarget.ContactNum!=_crmTextTarget.ContactNum || crmTextTarget.PatNum!=_crmTextTarget.PatNum;
			_crmTextTarget=crmTextTarget;
			if(isOther) {
				_commSendCheck=null;
				_codeRefusedAtSend=null;
				_isQuietRefusedAtSend=false;
			}
			FillLines(_crmUi?.LinesLastRead);
			Decide();
		}

		///<summary>Reads what the band needs (the lines, the templates, the check and the quiet hours) off the UI thread, then shows it. Called when the
		///band appears, at each refresh while the window is active, and after every send (14.4, 14.9).</summary>
		public async Task RefreshAsync() {
			CrmUi? crmUi=_crmUi;
			if(crmUi==null || crmUi.IsPreview || !crmUi.Session.Permissions.CanSendText || _crmTextTarget.IsNoCallerId) {
				return;
			}
			CrmTextTarget crmTextTarget=_crmTextTarget;
			bool canCheck=crmUi.Session.Permissions.CanCheckText && crmUi.Session.CanWrite;
			(List<CommLine>? listLines,List<WorkflowTemplate> listTemplates,CommSendCheck? commSendCheck,string quietHours) read;
			try {
				read=await Task.Run(() => {
					List<CommLine>? listLinesRead=crmUi.GetLinesCached();
					List<WorkflowTemplate> listTemplatesRead=crmUi.GetTemplatesCached();
					CommSendCheck? commSendCheckRead=null;
					string quietHoursRead="";
					if(canCheck) {
						commSendCheckRead=crmUi.Client.CheckTextable(crmTextTarget.ContactNum,crmTextTarget.ContactNum==null ? crmTextTarget.PatNum : null);
						if(commSendCheckRead.NeedsQuietHoursConfirmation==true || commSendCheckRead.Code=="quiet_hours") {
							quietHoursRead=CrmQuietHours.Describe(crmUi.GetCalendarCached(crmTextTarget.ClinicNum??0),crmUi.TimeProvider.GetUtcNow(),crmUi.Session.TimeZone);
						}
					}
					return (listLinesRead,listTemplatesRead,commSendCheckRead,quietHoursRead);
				});
			}
			catch(ApiException ex) {
				ApiLog.Write("The CRM could not check whether a text may go: "+ex.GetType().Name+" "+ex.Status);
				Decide();
				return;
			}
			if(crmTextTarget!=_crmTextTarget) {
				return;//another contact since
			}
			FillLines(read.listLines);
			FillTemplates(read.listTemplates);
			_commSendCheck=read.commSendCheck;
			if(read.commSendCheck!=null) {
				//The check is the API's word now: a reason given at the send stands only while the check agrees.
				_codeRefusedAtSend=null;
				_isQuietRefusedAtSend=false;
			}
			_quietHours=read.quietHours;
			Decide();
		}

		///<summary>For the gallery: the band in a state, as if read and typed.</summary>
		public void ShowPreview(CommSendCheck? commSendCheck,string quietHours,string words,byte[]? arrayPicture,bool isPicturePreparing,string message,
			bool isMessageProblem,string? codeRefusedAtSend=null,bool isSending=false,bool isOptOutOpen=false,string optOutHow="")
		{
			_commSendCheck=commSendCheck;
			_quietHours=quietHours;
			_codeRefusedAtSend=codeRefusedAtSend;
			SetWords(words);
			if(isPicturePreparing) {
				_crmTextDraft.BeginPicture();
			}
			else if(arrayPicture!=null) {
				_crmTextDraft.EndPicture(_crmTextDraft.BeginPicture(),arrayPicture);
			}
			_message=message;
			_isMessageProblem=isMessageProblem;
			_isSending=isSending;
			_isOptOutOpen=isOptOutOpen;
			textOptOutHow.Text=optOutHow;
			ShowPicture();
			Decide();
		}

		private void FillLines(List<CommLine>? listLines) {
			if(listLines==null) {
				return;
			}
			List<CommLine> listLinesText=listLines.Where(x => x.CanText && x.State!="Disabled").ToList();
			long? lineNumSelected=comboFrom.SelectedIndex<0 ? (long?)null : comboFrom.GetSelected<CommLine>()?.LineNum;
			_listLinesText=listLinesText;
			comboFrom.Items.Clear();
			foreach(CommLine commLine in listLinesText) {
				comboFrom.Items.Add(CommFormat.Clean(commLine.Name,100),commLine);
			}
			int index=listLinesText.FindIndex(x => x.LineNum==lineNumSelected);
			if(index<0) {
				index=listLinesText.FindIndex(x => x.IsDefaultForTexts==true && x.ClinicNum==_crmTextTarget.ClinicNum && _crmTextTarget.ClinicNum>0);
			}
			if(index<0) {
				index=listLinesText.FindIndex(x => x.IsDefaultForTexts==true);
			}
			if(listLinesText.Count>0) {
				comboFrom.SelectedIndex=Math.Max(0,index);
			}
		}

		private void FillTemplates(List<WorkflowTemplate> listTemplates) {
			int count=comboTemplate.Items.Count;
			if(count==listTemplates.Count+1 && count>1) {
				return;//unchanged (the list is cached)
			}
			comboTemplate.Items.Clear();
			if(listTemplates.Count==0) {
				return;
			}
			comboTemplate.Items.Add("(choose one)",(WorkflowTemplate?)null);
			foreach(WorkflowTemplate workflowTemplate in listTemplates) {
				comboTemplate.Items.Add(CrmTextTemplates.Name(workflowTemplate),workflowTemplate);
			}
			comboTemplate.SelectedIndex=0;
		}

		///<summary>The line the text goes from: the one chosen, else the default.</summary>
		private CommLine? LineChosen() {
			if(comboFrom.SelectedIndex>=0) {
				return comboFrom.GetSelected<CommLine>();
			}
			return _listLinesText.FirstOrDefault(x => x.IsDefaultForTexts==true)??_listLinesText.FirstOrDefault();
		}
		#endregion Setting up

		#region State
		///<summary>Whether the box has words or a picture (closing the window asks first, 14.3).</summary>
		public bool HasDraft {
			get {
				return _crmTextDraft.Words.Trim()!="" || _crmTextDraft.Picture!=null;
			}
		}

		///<summary>Whether the band is shown.</summary>
		public bool IsShown {
			get {
				return _crmTextBandState.Kind!=CrmTextBandKind.Absent;
			}
		}

		///<summary>The band's height for its parent's layout, from the height that the band and the list under it share. The box is six lines high at the
		///window's usual smallest size (five where the list would be short of room), and takes a quarter of what a larger window has more, up to twelve;
		///the list takes the rest. The height is the same in every state, and more while Asked not to be texted? is open.</summary>
		public double GetBandHeight(double heightShared) {
			if(!IsShown) {
				return 0;
			}
			double heightRows=Pitch+RowGap+FieldHeight;
			double height=heightShared-heightRows;//for the box and the list
			double heightLine=HeightOfLine();
			int lines=LinesBoxSmallest+(int)Math.Max(0,Math.Floor((height-HeightSharedGrows)/4/heightLine));
			lines=Math.Min(lines,LinesBoxMost);
			if(height-BoxHeight(lines)<HeightListAtLeast) {
				lines=LinesBoxTight;
			}
			return heightRows+BoxHeight(lines)+(_isOptOutOpen ? HeightOptOut : 0);
		}

		private const double HeightOptOut=RowGap+Pitch+FieldHeight;

		private double BoxHeight(int lines) {
			return Math.Ceiling(lines*HeightOfLine())+10;
		}

		private double HeightOfLine() {
			return Measure("Ag",labelHint,double.PositiveInfinity).Height;
		}

		///<summary>Words to start with (a confirmation message, where the replaced patient text window opened with one), unless something is typed.
		///</summary>
		public void SetStartingWords(string words) {
			if(_crmTextDraft.Words!="" || string.IsNullOrWhiteSpace(words)) {
				return;
			}
			SetWords(words);
			Decide();
		}

		///<summary>The keyboard to the box (a reply from the inbox, 14.7; and after a send).</summary>
		public void FocusBox() {
			if(textMessage.Visible && textMessage.IsEnabled) {
				textMessage.Focus();
			}
		}

		private void Decide() {
			CrmUi? crmUi=_crmUi;
			if(crmUi==null) {
				return;
			}
			CrmPermissions crmPermissions=crmUi.Session.Permissions;
			CrmTextBandInput crmTextBandInput=new CrmTextBandInput {
				CanSend=crmPermissions.CanSendText,
				CanCheck=crmPermissions.CanCheckText,
				IsNoCallerId=_crmTextTarget.IsNoCallerId,
				State=crmUi.Session.State,
				MessageEnded=crmUi.Session.MessageEnded,
				IsApiAnswering=crmUi.Session.IsApiAnswering,
				Check=_commSendCheck,
				CodeRefusedAtSend=_codeRefusedAtSend,
				TitleRefusedAtSend=_titleRefusedAtSend,
				HasTextService=CommFormat.HasTextService(crmUi.LinesLastRead),
				QuietHours=_quietHours,
				IsQuietRefusedAtSend=_isQuietRefusedAtSend,
				HasChart=_crmTextTarget.ChartPatNum>0,
			};
			_crmTextBandState=CrmTextBand.Decide(crmTextBandInput);
			Visibility=_crmTextBandState.Kind==CrmTextBandKind.Absent ? Visibility.Collapsed : Visibility.Visible;
			if(_crmTextBandState.Kind==CrmTextBandKind.Absent) {
				return;
			}
			CommLine? commLine=LineChosen();
			labelToFrom.Text=_listLinesText.Count>1 ? "To "+CommFormat.FormatPhone(_crmTextTarget.Phone)+", from"
				: CommFormat.TextToFrom(_crmTextTarget.Phone,commLine==null ? "" : CommFormat.Clean(commLine.Name,100));
			comboFrom.Visible=_listLinesText.Count>1;
			bool isReason=_crmTextBandState.Kind==CrmTextBandKind.Reason;
			labelReason.Text=isReason ? _crmTextBandState.Reason : "";
			linkOpenChart.Visible=isReason && _crmTextBandState.IsOpenChartShown;
			ShowCounter();
			bool canWrite=_crmTextBandState.IsWriteAllowed && !_isSending;
			textMessage.ReadOnly=_crmTextBandState.IsBoxReadOnly || _isSending;
			int maxPictureBytes=commLine?.MaxPictureBytes??0;
			butPicture.Visible=!isReason && crmPermissions.CanReadLines;
			butPicture.IsEnabled=canWrite && maxPictureBytes>0;
			butPicture.ToolTipText=maxPictureBytes>0 ? "Choose a picture to send with the text (JPEG, PNG, GIF or BMP)."
				: "The texting line takes no pictures.";
			butRemovePicture.IsEnabled=!_isSending;
			comboTemplate.IsEnabled=canWrite && !_crmTextBandState.IsBoxReadOnly;
			comboFrom.IsEnabled=canWrite;
			butSend.Text=_crmTextBandState.IsQuiet ? "Send any_way" : "Send te_xt";
			butSend.Visible=!isReason;
			linkOptOut.Visible=!isReason && crmPermissions.CanRecordOptOut && !_crmTextTarget.IsOptedOut && !_isOptOutOpen;
			linkOptOut.IsEnabled=canWrite;
			butOptOutRecord.IsEnabled=canWrite;
			ShowLastRow();
			SetSendEnabled();
			LayOutBand();
		}

		private void ShowCounter() {
			CommTextCount commTextCount=CommTextLength.Count(_crmTextDraft.Words,_crmTextDraft.Picture!=null || _crmTextDraft.IsPicturePreparing);
			labelCounter.Text=commTextCount.Words;
			labelCounter.ColorText=UiTheme.GetColorWpf(commTextCount.IsProblem ? EnumUiColor.Danger : EnumUiColor.TextSecondary);
		}

		///<summary>The last row: the band's message (the last send, the check), the quiet hours, a picture's problem, else the hint.</summary>
		private void ShowLastRow() {
			List<string> listParts=new List<string>();
			bool isProblem=false;
			if(_crmTextBandState.IsQuiet) {
				listParts.Add(_crmTextBandState.QuietLine);
			}
			if(_pictureProblem!="") {
				listParts.Add(_pictureProblem);
				isProblem=true;
			}
			if(_message!="") {
				listParts.Add(_message);
				isProblem|=_isMessageProblem;
			}
			else if(_crmTextBandState.Message!="") {
				listParts.Add(_crmTextBandState.Message);
				isProblem|=_crmTextBandState.IsMessageProblem;
			}
			if(listParts.Count==0) {
				listParts.Add(CommFormat.TextHint);
			}
			labelHint.Text=string.Join(" ",listParts);
			labelHint.ColorText=UiTheme.GetColorWpf(isProblem ? EnumUiColor.Danger : EnumUiColor.TextSecondary);
		}

		private void SetSendEnabled() {
			CommTextCount commTextCount=CommTextLength.Count(_crmTextDraft.Words,_crmTextDraft.Picture!=null);
			bool hasWords=commTextCount.Composed.Trim()!="";
			butSend.IsEnabled=_crmTextBandState.IsSendAllowed && !_isSending && hasWords && !commTextCount.IsProblem && !_crmTextDraft.IsPicturePreparing
				&& !_crmTextBandState.IsBoxReadOnly;
		}

		///<summary>The band's rows (14.3), laid out from the grid's numbers, in the height that the window gave it (GetBandHeight).</summary>
		private void LayOutBand() {
			double width=ActualWidth>0 ? ActualWidth : Width;
			double height=double.IsNaN(Height) ? ActualHeight : Height;
			if(double.IsNaN(width) || width<=0 || height<=0) {
				return;
			}
			double widthInner=width-Pad*2;
			bool isReason=_crmTextBandState.Kind==CrmTextBandKind.Reason;
			//Row 1: the title, to and from, the templates at the right.
			double x=Pad;
			labelTitle.Width=Math.Ceiling(MeasureText(labelTitle.Text,labelTitle))+8;
			Place(labelTitle,x,0,labelTitle.Width,FieldHeight);
			x+=labelTitle.Width+6;
			//The templates fill the box: not offered while a reason takes its place.
			double widthTemplates=comboTemplate.Items.Count>0 && !isReason ? labelTemplate.Width+6+comboTemplate.Width : 0;
			labelTemplate.Visible=widthTemplates>0;
			comboTemplate.Visible=widthTemplates>0;
			if(widthTemplates>0) {
				Place(comboTemplate,width-Pad-comboTemplate.Width,0,comboTemplate.Width,FieldHeight);
				Place(labelTemplate,width-Pad-comboTemplate.Width-6-labelTemplate.Width,0,labelTemplate.Width,FieldHeight);
			}
			double widthToFrom=Math.Ceiling(MeasureText(labelToFrom.Text,labelToFrom))+8;
			double xRight=width-Pad-(widthTemplates>0 ? widthTemplates+Pad : 0);
			if(comboFrom.Visible) {
				double widthCombo=Math.Min(comboFrom.Width,Math.Max(80,xRight-x-widthToFrom-6));
				Place(labelToFrom,x,0,widthToFrom,FieldHeight);
				Place(comboFrom,x+widthToFrom+6,0,widthCombo,FieldHeight);
			}
			else {
				Place(labelToFrom,x,0,Math.Max(0,Math.Min(widthToFrom,xRight-x)),FieldHeight);
			}
			//The last row: the hint or the message, the counter, and at its end Asked not to be texted?.
			bool hasPicture=!isReason && (_crmTextDraft.Picture!=null || _crmTextDraft.IsPicturePreparing);
			bool isMessage=labelHint.Text!=CommFormat.TextHint;
			bool hasCounter=!isReason && labelCounter.Text!="";
			double widthCounter=Math.Ceiling(MeasureText(labelCounter.Text,labelCounter))+8;
			double widthOptOut=linkOptOut.Visible ? Math.Ceiling(MeasureText(linkOptOut.Text,labelHint))+12 : 0;
			double widthLast=widthInner-(widthOptOut>0 ? widthOptOut+Pad : 0);
			bool isCounterBeside=Math.Ceiling(MeasureText(labelHint.Text,labelHint))+8+Pad+widthCounter<=widthLast;
			//A row between the box and the last one for the picture, and for a counter too long to stand beside the hint or the message (always in quiet
			//hours, so that nothing moves with the first letter).
			bool isMiddleRow=hasPicture || (!isReason && ((isMessage && _crmTextBandState.IsQuiet) || (hasCounter && !isCounterBeside)));
			bool isCounterLast=hasCounter && !isMiddleRow;
			double heightMiddle=hasPicture ? ButtonHeight : Math.Ceiling(HeightOfLine())+2;
			double widthHint=Math.Max(0,widthLast-(isCounterLast ? widthCounter+Pad : 0));
			double heightHint=Math.Max(FieldHeight,Math.Ceiling(Measure(labelHint.Text,labelHint,Math.Max(1,widthHint-4)).Height)+2);
			double yOptOut=height-(_isOptOutOpen ? HeightOptOut-RowGap : 0);
			double yLast=yOptOut-(_isOptOutOpen ? RowGap : 0)-heightHint;
			Place(labelHint,Pad,yLast,widthHint,heightHint);
			Place(linkOptOut,width-Pad-widthOptOut,yLast,widthOptOut,FieldHeight);
			double yMiddle=yLast-(hasPicture ? RowGap : 0)-heightMiddle;
			//The box with Send text and Picture... beside it, or the reason in its place.
			double y=Pitch;
			double heightBox=Math.Max(FieldHeight,(isMiddleRow ? yMiddle : yLast)-RowGap-y);
			butSend.Width=Math.Max(90,Math.Ceiling(MeasureText(butSend.Text.Replace("_",""),labelTitle))+24);
			double widthBox=Math.Max(80,widthInner-Pad-butSend.Width);
			labelReason.Visible=isReason;
			if(isReason) {
				double widthLink=linkOpenChart.Visible ? Math.Ceiling(MeasureText(linkOpenChart.Text,labelReason))+12 : 0;
				Place(labelReason,Pad,y,Math.Max(0,widthInner-(widthLink>0 ? widthLink+Pad : 0)),ReasonHeight);
				Place(linkOpenChart,width-Pad-widthLink,y,widthLink,FieldHeight);
				//The words typed before stay readable, to copy (14.3), under the reason.
				textMessage.Visible=_crmTextDraft.Words!="";
				Place(textMessage,Pad,y+ReasonHeight+RowGap,widthInner,Math.Max(FieldHeight,heightBox-ReasonHeight-RowGap));
			}
			else {
				textMessage.Visible=true;
				Place(textMessage,Pad,y,widthBox,heightBox);
			}
			Place(butSend,width-Pad-butSend.Width,y,butSend.Width,ButtonHeight);
			butPicture.Visible=!isReason && butPicture.Visible;
			Place(butPicture,width-Pad-butSend.Width,y+ButtonHeight+RowGap,butSend.Width,ButtonHeight);
			//The picture's row.
			x=Pad;
			pictureBoxPreview.Visible=hasPicture && _crmTextDraft.Picture!=null;
			labelPicture.Visible=hasPicture;
			butRemovePicture.Visible=hasPicture;
			if(pictureBoxPreview.Visible) {
				Place(pictureBoxPreview,x,yMiddle,ButtonHeight,ButtonHeight);
				x+=ButtonHeight+6;
			}
			if(hasPicture) {
				double widthPicture=Math.Ceiling(MeasureText(labelPicture.Text,labelPicture))+8;
				Place(labelPicture,x,yMiddle,widthPicture,ButtonHeight);
				x+=widthPicture+6;
				Place(butRemovePicture,x,yMiddle,butRemovePicture.Width,ButtonHeight);
				x+=butRemovePicture.Width+Pad;
			}
			//The counter, at the right: under the box in the picture's row, else before Asked not to be texted?.
			labelCounter.Visible=hasCounter;
			double xCounterEnd=isMiddleRow ? Pad+widthBox : Pad+widthLast;
			if(isMiddleRow && x+widthCounter>xCounterEnd) {
				xCounterEnd=width-Pad;
			}
			double xCounter=Math.Max(isMiddleRow ? x : Pad,xCounterEnd-widthCounter);
			Place(labelCounter,xCounter,isMiddleRow ? yMiddle : yLast,Math.Max(0,xCounterEnd-xCounter),isMiddleRow ? heightMiddle : FieldHeight);
			//The opt-out box in place under the band (14.8).
			labelOptOutAsk.Visible=_isOptOutOpen;
			textOptOutHow.Visible=_isOptOutOpen;
			butOptOutRecord.Visible=_isOptOutOpen;
			labelOptOutRule.Visible=_isOptOutOpen;
			labelOptOutAsk.Width=Math.Ceiling(MeasureText(labelOptOutAsk.Text,labelOptOutAsk))+8;
			Place(labelOptOutAsk,Pad,yOptOut,labelOptOutAsk.Width,FieldHeight);
			double xText=Pad+labelOptOutAsk.Width+6;
			double widthText=Math.Max(80,width-Pad-butOptOutRecord.Width-Pad-xText);
			Place(textOptOutHow,xText,yOptOut,widthText,FieldHeight);
			Place(butOptOutRecord,xText+widthText+Pad,yOptOut-0.5,butOptOutRecord.Width,ButtonHeight);
			Place(labelOptOutRule,xText,yOptOut+Pitch,Math.Max(0,width-Pad-xText),FieldHeight);
		}

		private static void Place(FrameworkElement frameworkElement,double x,double y,double width,double height) {
			frameworkElement.HorizontalAlignment=HorizontalAlignment.Left;
			frameworkElement.VerticalAlignment=VerticalAlignment.Top;
			frameworkElement.Margin=new Thickness(x,y,0,0);
			frameworkElement.Width=Math.Max(0,width);
			frameworkElement.Height=Math.Max(0,height);
		}

		private static double MeasureText(string text,WpfControls.UI.Label label) {
			return Measure(text,label,double.PositiveInfinity).Width;
		}

		///<summary>The size of a text in a label's font, wrapped at a width.</summary>
		private static Size Measure(string text,WpfControls.UI.Label label,double width) {
			TextBlock textBlock=new TextBlock { Text=text,FontSize=label.FontSize,FontFamily=label.FontFamily,FontWeight=label.IsBold ? FontWeights.Bold : FontWeights.Normal,
				TextWrapping=double.IsInfinity(width) ? TextWrapping.NoWrap : TextWrapping.Wrap };
			textBlock.Measure(new Size(width,double.PositiveInfinity));
			return textBlock.DesiredSize;
		}
		#endregion State

		#region The box and the picture
		private void SetWords(string words) {
			_isSettingText=true;
			try {
				textMessage.Text=words;
			}
			finally {
				_isSettingText=false;
			}
			_crmTextDraft.SetWords(words);
		}

		private void TextMessage_TextChanged(object? sender,EventArgs e) {
			if(_isSettingText) {
				return;
			}
			_crmTextDraft.SetWords(textMessage.Text);
			if(_message!="" && !_isSending) {
				_message="";
			}
			ShowCounter();
			ShowLastRow();
			SetSendEnabled();
			LayOutBand();
		}

		private void TextMessage_PreviewKeyDown(object sender,KeyEventArgs e) {
			//Enter is a new line; Ctrl+Enter sends (14.3).
			if(e.Key==Key.Enter && Keyboard.Modifiers==ModifierKeys.Control) {
				e.Handled=true;
				if(butSend.IsEnabled && butSend.Visible) {
					butSend_Click(this,EventArgs.Empty);
				}
			}
		}

		///<summary>Alt+X (Send text) and Alt+I (Picture...), from the window's key handling.</summary>
		public bool HandleAltKey(KeyEventArgs e) {
			if(butSend.Visible && butSend.IsAltKey(Key.X,e)) {
				butSend_Click(this,EventArgs.Empty);
				return true;
			}
			if(butSend.Visible && _crmTextBandState.IsQuiet && butSend.IsAltKey(Key.W,e)) {
				butSend_Click(this,EventArgs.Empty);
				return true;
			}
			if(butPicture.Visible && butPicture.IsAltKey(Key.I,e)) {
				butPicture_Click(this,EventArgs.Empty);
				return true;
			}
			return false;
		}

		private async void butPicture_Click(object? sender,EventArgs e) {
			int maxPictureBytes=LineChosen()?.MaxPictureBytes??0;
			if(!butPicture.IsEnabled || maxPictureBytes<=0) {
				return;
			}
			Microsoft.Win32.OpenFileDialog openFileDialog=new Microsoft.Win32.OpenFileDialog { Filter=CommTextPicture.FileFilter,Multiselect=false };
			if(openFileDialog.ShowDialog()!=true) {
				return;
			}
			string path=openFileDialog.FileName;
			int version=_crmTextDraft.BeginPicture();
			_pictureProblem="";
			labelPicture.Text="Getting the picture ready...";
			ShowPicture();
			Decide();
			CommTextPictureResult commTextPictureResult;
			try {
				//Made ready on a background thread (14.3.2): the file is untrusted, bounded and decoded from memory.
				commTextPictureResult=await Task.Run(() => CommTextPicture.FromFile(path,maxPictureBytes));
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is InvalidOperationException) {
				commTextPictureResult=new CommTextPictureResult { Problem="Open PMS cannot read this file ("+ex.GetType().Name+")." };
			}
			if(!_crmTextDraft.EndPicture(version,commTextPictureResult.Jpeg)) {
				return;//a later choice, or Remove, since
			}
			_pictureProblem=commTextPictureResult.Problem;
			ShowPicture();
			Decide();
		}

		private void butRemovePicture_Click(object? sender,EventArgs e) {
			_crmTextDraft.RemovePicture();
			_pictureProblem="";
			ShowPicture();
			Decide();
		}

		///<summary>The picture's preview and size ("412 KB"), or "Getting the picture ready...".</summary>
		private void ShowPicture() {
			byte[]? arrayJpeg=_crmTextDraft.Picture;
			if(arrayJpeg==null) {
				pictureBoxPreview.image.Source=null;
				labelPicture.Text=_crmTextDraft.IsPicturePreparing ? "Getting the picture ready..." : "";
				return;
			}
			labelPicture.Text=CommFormat.SizeText(arrayJpeg.Length);
			try {
				BitmapImage bitmapImage=new BitmapImage();
				bitmapImage.BeginInit();
				bitmapImage.CacheOption=BitmapCacheOption.OnLoad;
				bitmapImage.DecodePixelHeight=48;
				bitmapImage.StreamSource=new MemoryStream(arrayJpeg,writable:false);
				bitmapImage.EndInit();
				pictureBoxPreview.image.Source=bitmapImage;
			}
			catch(Exception ex) when(ex is NotSupportedException || ex is IOException || ex is ArgumentException) {
				pictureBoxPreview.image.Source=null;//the picture made ready is ours: a preview that cannot be drawn is only not shown
			}
		}

		private async void comboTemplate_SelectionChangeCommitted(object? sender,EventArgs e) {
			WorkflowTemplate? workflowTemplate=comboTemplate.SelectedIndex<=0 ? null : comboTemplate.GetSelected<WorkflowTemplate>();
			comboTemplate.SelectedIndex=0;
			CrmUi? crmUi=_crmUi;
			if(workflowTemplate==null || crmUi==null) {
				return;
			}
			long? patNum=_crmTextTarget.ChartPatNum>0 ? _crmTextTarget.ChartPatNum : _crmTextTarget.PatNum;
			if(!CrmTextTemplates.CanUse(workflowTemplate,patNum)) {
				_message=CrmTextTemplates.TipNeedsChart;
				_isMessageProblem=true;
				ShowLastRow();
				return;
			}
			string words;
			if(patNum>0) {
				try {
					long patNumFill=patNum!.Value;
					WorkflowTemplatePreview workflowTemplatePreview=await CrmUi.RunAsync(this,() => crmUi.Client.FillTemplate(workflowTemplate.TemplateNum,patNumFill));
					words=workflowTemplatePreview.Body;
				}
				catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
					_message=CrmUi.GetMessage(ex);
					_isMessageProblem=true;
					ShowLastRow();
					return;
				}
			}
			else {
				words=workflowTemplate.Body;
			}
			string current=_crmTextDraft.Words;
			SetWords(current.Trim()=="" ? words : current.TrimEnd()+"\r\n"+words);
			_message="";
			Decide();
			FocusBox();
		}
		#endregion The box and the picture

		#region Sending (14.5)
		private async void butSend_Click(object? sender,EventArgs e) {
			CrmUi? crmUi=_crmUi;
			if(crmUi==null || _isSending || !butSend.IsEnabled) {
				return;
			}
			CommTextCount commTextCount=CommTextLength.Count(_crmTextDraft.Words,_crmTextDraft.Picture!=null);
			if(commTextCount.IsProblem || commTextCount.Composed.Trim()=="") {
				return;
			}
			CommTextSend commTextSend=new CommTextSend { Body=commTextCount.Composed };
			if(_crmTextTarget.ContactNum!=null) {
				commTextSend.ContactNum=_crmTextTarget.ContactNum;
			}
			else {
				commTextSend.PatNum=_crmTextTarget.PatNum;
			}
			if(_listLinesText.Count>1 && LineChosen()!=null) {
				commTextSend.LineNum=LineChosen()!.LineNum;
			}
			if(_crmTextBandState.IsQuiet) {
				commTextSend.AllowQuietHours=true;//Send anyway
			}
			string key=_crmTextDraft.KeyForSend();
			byte[]? arrayPicture=_crmTextDraft.Picture;
			_isSending=true;
			_message=arrayPicture==null ? "Sending the text..." : "Sending the text and its picture (up to two minutes)...";
			_isMessageProblem=false;
			Decide();
			CrmTextSendOutcome crmTextSendOutcome;
			try {
				CommTextSendAnswer commTextSendAnswer=await Task.Run(() => crmUi.Client.SendText(commTextSend,key,arrayPicture));
				crmTextSendOutcome=CrmTextSendResult.FromAnswer(commTextSendAnswer,crmUi.Session.TimeZone);
				//The program's log: the TextNum and the outcome only, never the words, the number or the picture.
				ApiLog.Write("The CRM sent a text: TextNum "+commTextSendAnswer.Text.TextNum.ToString(CultureInfo.InvariantCulture)+", "
					+CommFormat.Clean(commTextSendAnswer.Text.State,20)+(commTextSendAnswer.IsReplayed ? ", replayed" : ""));
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				crmTextSendOutcome=CrmTextSendResult.FromException(ex,CommFormat.HasTextService(crmUi.LinesLastRead));
				ApiLog.Write("The CRM's text was not sent: "+ex.GetType().Name+" "+((ex as ApiException)?.Status??0).ToString(CultureInfo.InvariantCulture)
					+" "+((ex as ApiException)?.Code??""));
			}
			_isSending=false;
			_crmTextDraft.Apply(crmTextSendOutcome);
			if(crmTextSendOutcome.IsCleared || crmTextSendOutcome.IsPictureDropped) {
				_pictureProblem="";
				ShowPicture();
			}
			if(crmTextSendOutcome.IsCleared) {
				SetWords("");
			}
			_codeRefusedAtSend=crmTextSendOutcome.ReasonCode;
			_titleRefusedAtSend=crmTextSendOutcome.ReasonTitle;
			_isQuietRefusedAtSend=crmTextSendOutcome.IsQuiet;
			_message=crmTextSendOutcome.Message;
			_isMessageProblem=crmTextSendOutcome.IsProblem;
			if(crmTextSendOutcome.IsQuiet && _quietHours=="") {
				string quietHours=await Task.Run(() => CrmQuietHours.Describe(crmUi.GetCalendarCached(_crmTextTarget.ClinicNum??0),crmUi.TimeProvider.GetUtcNow(),
					crmUi.Session.TimeZone));
				_quietHours=quietHours;
			}
			Decide();
			FocusBox();
			if(crmTextSendOutcome.Text!=null) {
				TextSent?.Invoke(this,crmTextSendOutcome.Text);
			}
			if(!crmTextSendOutcome.IsNoAnswer && !crmTextSendOutcome.IsEnded) {
				string message=_message;
				bool isMessageProblem=_isMessageProblem;
				await RefreshAsync();//the check after every send (14.4)
				_message=message;
				_isMessageProblem=isMessageProblem;
				ShowLastRow();
			}
		}
		#endregion Sending

		#region Asked not to be texted? (14.8) and Open chart
		private void linkOptOut_LinkClicked(object? sender,EventArgs e) {
			_isOptOutOpen=true;
			textOptOutHow.Text="";
			Decide();
			HeightChanged?.Invoke(this,EventArgs.Empty);
			textOptOutHow.Focus();
		}

		private void CloseOptOut() {
			_isOptOutOpen=false;
			textOptOutHow.Text="";
			Decide();
			HeightChanged?.Invoke(this,EventArgs.Empty);
		}

		private void TextOptOutHow_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(e.Key==Key.Escape) {
				e.Handled=true;
				CloseOptOut();
				FocusBox();
			}
			else if(e.Key==Key.Enter) {
				e.Handled=true;
				butOptOutRecord_Click(this,EventArgs.Empty);
			}
		}

		///<summary>Whether the opt-out box is open (Esc closes it first, before the window).</summary>
		public bool IsOptOutOpen {
			get {
				return _isOptOutOpen;
			}
		}

		private async void butOptOutRecord_Click(object? sender,EventArgs e) {
			CrmUi? crmUi=_crmUi;
			string? phone=_crmTextTarget.Phone;
			if(crmUi==null || string.IsNullOrWhiteSpace(phone)) {
				return;
			}
			string how=textOptOutHow.Text.Trim();
			CommOptOutRecorded commOptOutRecorded;
			try {
				commOptOutRecorded=await CrmUi.RunAsync(this,() => crmUi.Client.RecordTextOptOut(phone!,how));
			}
			catch(Exception ex) when(ex is ApiException || ex is ArgumentException) {
				_message=CrmUi.GetMessage(ex);
				_isMessageProblem=true;
				ShowLastRow();
				return;
			}
			ApiLog.Write("The CRM recorded that a number asked not to be texted.");
			_crmTextTarget.IsOptedOut=true;
			_codeRefusedAtSend="opted_out";//the band shows the STOP reason at once; the check confirms it
			_message="";
			CloseOptOut();
			OptOutRecorded?.Invoke(this,EventArgs.Empty);
			await RefreshAsync();
			OptOutTextL.Show(commOptOutRecorded.OptOutText?.State,commOptOutRecorded.OptOutText?.Reason);
		}

		private void linkOpenChart_LinkClicked(object? sender,EventArgs e) {
			if(_crmTextTarget.ChartPatNum>0) {
				_crmUi?.ActionOpenPatient(_crmTextTarget.ChartPatNum!.Value);
			}
		}
		#endregion Asked not to be texted?
	}
}
