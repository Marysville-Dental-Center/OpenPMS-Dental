using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using SparksToothChart;
using WpfControls.UI;

namespace OpenPmsDental
{
	///<summary>Summary description for ContrPerio.</summary>
	public partial class ContrPerio : System.Windows.Forms.Control{
		#region Fields - public
		///<summary>Perio security:  False will only allow user to see information but not edit.</summary>
		public bool AllowPerioEdit;
		///<summary>True if all gingival margin values entered should be positive. (Stored in DB as negative.)</summary>
		public bool GingMargPlus;
		///<summary>Auto advance sequence</summary>
		public EnumAdvanceSequence EnumAdvanceSequence_=EnumAdvanceSequence.MaxFirst;
		///<summary>Current direction of the perio exam sequence</summary>
		public EnumCurrentDirection EnumCurrentDirection_;
		public LayoutManagerForms LayoutManager=new LayoutManagerForms();
		///<summary>Stores the column,row of the currently selected cell(s).</summary>
		public List<ColRow> ListColRowsSelected;
		///<summary>List of all perio exams for the current patient.</summary>
		public List<PerioExam> ListPerioExams;
		///<summary>List of all perio measures for the current patient, with all exams mingled.</summary>
		public List<PerioMeasure> ListPerioMeasures;
		///<summary>Keeps track of what has changed for current exam.  This object contains an toothnum int and a PerioSequenceType enum.</summary>
		public List<PerioMeasureItem> ListPerioMeasureItemsChanged;
		//public PerioExam PerioExamCur;
		///<summary>Causes each data entry to be entered three times. Also, if the data is a bleeding flag entry, then it changes the behavior by causing it to advance also.</summary>
		public bool ThreeAtATime;
		#endregion Fields - public

		#region Fields - private
		///<summary>Color of the main background.</summary>
		private Color _colorBack;
		///<summary>Gray color of the background section of the shorter inner rows, and of the skipped teeth, on paper and in saved pictures. The screen
		///has UiTheme's ChartBand.</summary>
		private Color _colorBackShort;
		///<summary>Color of the dot over a number representing blood.</summary>
		private Color _colorBlood;
		///<summary>Color of the dot over a number representing calculus.</summary>
		private Color _colorCalc;
		///<summary>Color of a highlighted cell.</summary>
		private Color _colorHighlight;
		///<summary>Color of the outer border and the major black dividers.</summary>
		private Color _colorLinesMain;
		///<summary>Color of the vertical lines between each tooth.</summary>
		private Color _colorLinesMinor;
		///<summary>Color of previous measurements from a different exam. Slightly grey.</summary>
		private Color _colorOldText;
		///<summary>Color of previous red measurements from a different exam. Lighter red.</summary>
		private Color _colorOldTextRed;
		///<summary>Color of the dot over a number representing plaque.</summary>
		private Color _colorPlaque;
		///<summary>Color of red probing depths.</summary>
		private Color _colorRedText;
		///<summary>Color of the text of a skipped tooth.</summary>
		private Color _colorSkip;
		///<summary>Color of the dot over a number representing suppuration.</summary>
		private Color _colorSuppuration;
		///<summary>Since it's complex to compute X coordinate of each cell, the values are stored in this array.  Used by GetBounds and mouse clicking.</summary>
		private float[] _colPosArray;
		///<summary>Required designer variable.</summary>
		private System.ComponentModel.Container components = null;
		///<summary>Height of one row of probing. Gives a little extra room for bleeding.</summary> 
		private int _heightProb;
		///<summary>PERIO-MARKS (docs/specs/perio-marks.md): the room above a probing number for its marks, of the row's 15.</summary>
		private const float HEIGHT_MARKS=6f;
		///<summary>PERIO-MARKS: what a probing row and its marks get more where the chart fills a window that has the room for it, before everything grows.</summary>
		private const float HEIGHT_MARKS_MORE=3f;
		///<summary>HEIGHT_MARKS as the chart is drawn now.</summary>
		private float _heightMarks;
		///<summary>The size in pixels of a grown chart's numbers: as if the marks had got no room first, as far as what is left of their row lets it.</summary>
		private float _pixelsNumber;
		///<summary>The rows' places with no room added, for GetYNow.</summary>
		private float[] _rowPosArrayPlain;
		private int _heightShowingPlain;
		///<summary>Height of one of the shorter rows (non probing).</summary> 
		private int _heightShort;
		///<summary>Because we want to stay on pixel alignment, and because scale varies, there will be some dead space at right and bottom.  This is the height not including that dead space.</summary> 
		private int _heightShowing;
		///<summary>Height of the 'tooth' sections. Right now, it just holds the tooth number.</summary> 
		private int _heightTooth;
		///<summary>The untranslated label last given to the gingival margin rows (PerioMeasures.TermGingMarg or TermRecession). Null until the first
		///exam is loaded.</summary>
		private string _gingMarginTerm;
		///<summary>The index in PerioExams.List of the currently selected exam.</summary>
		private int _idxExamSelected;
		///<summary>PatNum's procedures: which teeth have an implant. Null until they are first asked for.</summary>
		private List<Procedure> _listProcedures=null;
		private long _patNum;
		///<summary>Valid values 1-32 int. Applies only to the current exam. Loaded from the db durring LoadData().</summary>
		private List<int> _listSkippedTeeth;
		///<summary>the offset when there are more rows than will display. Value is set at the same time as SelectedExam. So usually 0. Otherwise 1,2,3 or....</summary>
		private int _offsetExam;
		///<summary>This data array gets filled when loading an exam. It is altered as the user makes changes, and then the results are saved to the db by reading from this array.</summary>
		private PerioCell[,] _perioCellArray;
		///<summary>First dimension is either UF, UL, LF, or LL. Second dim is an array of the types of rows showing in that section.</summary>
		private PerioSequenceType[][] _perioSequenceTypeArray;
		private bool _isMouseDown;
		///<summary>A save is running, or its message is open.</summary>
		private bool _isSaving;
		///<summary>A new exam of SaveAsNewExam that could not be finished; it is deleted before the next try. 0 for none.</summary>
		private long _perioExamNumUnfinished;
		///<summary>Since it's complex to compute Y coordinate of each cell, the values are stored in this array.  Used by GetBounds and mouse clicking.</summary>
		private float[] _rowPosArray;
		///<summary>Constant 6. Rows of probing depths.</summary> 
		private int _rowsProbing6=6;
		///<summary>Valid values 1-32 int. User can highlight teeth by clicking their numbers, to mark them as skip tooth or (Open Dental 26.2) to add
		///flags to every site of them. The highighting is done completely separately from the normal highlighting functionality because multiple teeth
		///can be highlighted. A cell selection clears it.</summary>
		private ArrayList selectedTeeth;
		///<summary>Used when attempt to auto advance fails due to tooth 1, 32, or all teeth being skipped</summary>
		bool _shouldJumpBack=false;
		///<summary>Open Dental 26.2 "Show previous exams" (userodpref PerioCurrentExamOnly false). When false, the grid shows the values of the selected
		///exam only, probing and non-probing: no rows for earlier exams and no grayed values of earlier exams in the other rows.</summary>
		private bool _showPreviousExams=true;
		///<summary>Open Dental 26.2 "Show previous probing values" (userodpref PerioShowCurrentProbingOnly false). When false, earlier exams get no
		///probing rows, while the other rows still show their grayed values. Only counts while _showPreviousExams is true. False by default: a grid
		///that nobody configures (the perio image attached to a claim) shows only the selected exam's probing, as it did before 26.2.</summary>
		private bool _showPreviousProbing=false;
		///<summary>Width of the left column that holds descriptions and dates.</summary> 
		private int _widthLeft;
		///<summary>Because we want to stay on pixel alignment, and because scale varies, there will be some dead space at right and bottom.  This is the width not including that dead space.</summary> 
		private int _widthShowing;
		///<summary>33. Width of one tooth.  Each measurement is 10 (scalable), and each border is 1 (scalable).</summary> 
		private int _widthTooth;
		///<summary>FB-2d (3.1): true when the chart grows to fill its size (Perio Chart full screen). False for every other chart (the claim
		///attachment, printing, Save to Images), which keeps today's sizes.</summary>
		private bool _fitToSize;
		///<summary>FB-2d (3.1): the factors the chart is drawn at; 1 and 1 unless _fitToSize gives it more room.</summary>
		private PerioChartFit _perioChartFit=PerioChartFit.None;
		///<summary>FB-2d (3.1): the label and tooth number font grown by the height factor; null at factor 1 (Font is used).</summary>
		private Font _fontFit;
		///<summary>FB-2d (3.1): the font of the typed numbers when the chart is grown, about three quarters of a row; null at factor 1.</summary>
		private Font _fontNumberFit;
		#endregion Fields - private

		#region Constructor
		///<summary></summary>
		public ContrPerio(){
			//InitializeComponent();// This call is required by the Windows.Forms Form Designer.
			DoubleBuffered=true;
			//UI-2a-1 (docs/specs/ui-refresh-plan.md, sections 5.1 and 5.2, UQ-6): the perio chart draws with Font and is content, so it pins the font
			//it inherited until now, Microsoft Sans Serif 8.25. LayoutManager records and zooms it as before. The pin also holds the copy that
			//FormClaimEdit draws on its own for the claim attachment.
			Font=new Font("Microsoft Sans Serif",8.25f);
			this.BackColor = System.Drawing.SystemColors.Window;
			_colorLinesMain=Color.Black;
			//cBackShort=Color.FromArgb(237,237,237);//larger numbers will make it whiter
			_colorBackShort=Color.FromArgb(225,225,225);
			_colorHighlight=Color.FromArgb(158,146,142);//Color.DarkSalmon;
			_colorSkip=Color.LightGray;
			_colorLinesMinor=Color.Silver;
			//cHoriz=Color.LightGray;
			_colorBack=Color.White;
			//cHorizShort=Color.Silver;//or darkgrey
			_colorRedText=Color.Red;
			SetColors();
			_colorOldText=Color.FromArgb(120,120,120);
			_colorOldTextRed=Color.FromArgb(200,80,80);
			_perioSequenceTypeArray=new PerioSequenceType[4][];
			//The auto Att Ging row (24.4) sits between Ging Marg and MGJ in each section that has an MGJ row, so MGJ stays next to the probing rows
			//and the heavy divider lines of DrawGridlines keep their places.
			//Upper facial:
			_perioSequenceTypeArray[0]=new PerioSequenceType[6+_rowsProbing6];
			_perioSequenceTypeArray[0][0]=PerioSequenceType.Mobility;
			_perioSequenceTypeArray[0][1]=PerioSequenceType.Furcation;
			_perioSequenceTypeArray[0][2]=PerioSequenceType.CAL;
			_perioSequenceTypeArray[0][3]=PerioSequenceType.GingMargin;
			_perioSequenceTypeArray[0][4]=PerioSequenceType.AttGing;
			_perioSequenceTypeArray[0][5]=PerioSequenceType.MGJ;
			for(int i=0;i<_rowsProbing6;i++){
				_perioSequenceTypeArray[0][6+i]=PerioSequenceType.Probing;
			}
			//Upper lingual:
			_perioSequenceTypeArray[1]=new PerioSequenceType[3+_rowsProbing6];
			_perioSequenceTypeArray[1][0]=PerioSequenceType.Furcation;
			_perioSequenceTypeArray[1][1]=PerioSequenceType.CAL;
			_perioSequenceTypeArray[1][2]=PerioSequenceType.GingMargin;
			for(int i=0;i<_rowsProbing6;i++){
				_perioSequenceTypeArray[1][3+i]=PerioSequenceType.Probing;
			}
			//Lower lingual:
			_perioSequenceTypeArray[2]=new PerioSequenceType[5+_rowsProbing6];
			_perioSequenceTypeArray[2][0]=PerioSequenceType.Furcation;
			_perioSequenceTypeArray[2][1]=PerioSequenceType.CAL;
			_perioSequenceTypeArray[2][2]=PerioSequenceType.GingMargin;
			_perioSequenceTypeArray[2][3]=PerioSequenceType.AttGing;
			_perioSequenceTypeArray[2][4]=PerioSequenceType.MGJ;
			for(int i=0;i<_rowsProbing6;i++){
				_perioSequenceTypeArray[2][5+i]=PerioSequenceType.Probing;
			}
			//Lower facial:
			_perioSequenceTypeArray[3]=new PerioSequenceType[6+_rowsProbing6];
			_perioSequenceTypeArray[3][0]=PerioSequenceType.Mobility;
			_perioSequenceTypeArray[3][1]=PerioSequenceType.Furcation;
			_perioSequenceTypeArray[3][2]=PerioSequenceType.CAL;
			_perioSequenceTypeArray[3][3]=PerioSequenceType.GingMargin;
			_perioSequenceTypeArray[3][4]=PerioSequenceType.AttGing;
			_perioSequenceTypeArray[3][5]=PerioSequenceType.MGJ;
			for(int i=0;i<_rowsProbing6;i++){
				_perioSequenceTypeArray[3][6+i]=PerioSequenceType.Probing;
			}
			ClearDataArray();
			ListColRowsSelected=new List<ColRow>();
		}
		#endregion Constructor

		#region Events
		///<summary></summary>
		[Category("Property Changed")]
		[Description("Occurs when the control needs to change the auto advance direction to left.")]
		public event EventHandler DirectionChangedLeft;

		///<summary></summary>
		[Category("Property Changed")]
		[Description("Occurs when the control needs to change the auto advance direction to right.")]
		public event EventHandler DirectionChangedRight;

		///<summary>Occurs when the label of the gingival margin rows changes between Ging Marg and Recession (see GetGingMarginTerm).</summary>
		[Category("Property Changed")]
		[Description("Occurs when the label of the gingival margin rows changes between Ging Marg and Recession.")]
		public event EventHandler GingMarginTermChanged;
		#endregion Events

		#region Properties
		///<summary></summary>
		protected override Size DefaultSize{
			get{
				return new Size(590,665);
			}
		}

		///<summary>FB-2d (docs/specs/fb2d-windows-beside-the-program.md, 3.1): true when the chart grows to fill its size: wider site columns,
		///taller rows and larger text. Perio Chart sets it; printing and Save to Images turn it off while they draw, so they keep today's sizes.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public bool FitToSize{
			get{
				return _fitToSize;
			}
			set{
				if(_fitToSize==value){
					return;
				}
				_fitToSize=value;
				ComputeSizes();
				Invalidate();
			}
		}

		///<summary>FB-2d (3.1): the factors the chart is drawn at now (1 and 1 unless FitToSize gives it more room).</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public PerioChartFit PerioChartFitCur{
			get{
				return _perioChartFit;
			}
		}

		///<summary>The index in PerioExams.List of the currently selected exam.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public int IdxExamSelected{
			get{
				return _idxExamSelected;
			}
			set{
				_idxExamSelected=value;
				SetOffsetExam();
			}
		}
		#endregion Properties

		#region Methods - public
		///<summary>Accepts button clicks from window rather than the usual keyboard entry.  All validation MUST be done before the value is sent here.  Only valid values are b,s,p,c,j,g,f,m,or period (.). Numbers entered using overload.</summary>
		public void ButtonPressedLetter(string letter){
			DoForOperator(() => EnterLetterPressed(letter),GetBleedingFlagForLetter(letter)==BleedingFlags.None ? OperatorAct.Move : OperatorAct.Flag);//SCRIBE-5b
		}

		private void EnterLetterPressed(string letter){
			if(!AllowPerioEdit) {
				return;
			}
			BleedingFlags bleedingFlagsForTeeth=GetBleedingFlagForLetter(letter);
			if(bleedingFlagsForTeeth!=BleedingFlags.None && ListColRowsSelected.IsNullOrEmpty() && HasSelectedTeeth()) {
				//Open Dental 26.2: with teeth selected (their numbers clicked) and no cell selected, a flag goes to every site of every selected tooth.
				//Once, also with Triplets on.
				ToggleFlagOnSelectedTeeth(bleedingFlagsForTeeth);
				return;
			}
			if(ThreeAtATime){
				for(int i=0;i<3;i++)
					EnterValueLetter(letter);
			}
			else
				EnterValueLetter(letter);
		}

		///<summary>Accepts button clicks from window rather than the usual keyboard entry.  All validation MUST be done before the value is sent here.  Only valid values are numbers 0 through 19, and 101 to 109.</summary>
		public void ButtonPressedNumber(int number){
			DoForOperator(() => EnterNumberPressed(number),OperatorAct.Value);//SCRIBE-5b
		}

		private void EnterNumberPressed(int number){
			if(ListColRowsSelected.IsNullOrEmpty()) {
				return;
			}
			if(!AllowPerioEdit) {
				return;
			}
			if(GingMargPlus && _perioSequenceTypeArray[GetSection(ListColRowsSelected[0].Row)][GetSectionRow(ListColRowsSelected[0].Row)]==PerioSequenceType.GingMargin) {
				//Possible values for keyValue are 0-19,101-109
				if(number<100) {
					number=number%10;//in case the +10 was down when the number was pressed on the onscreen keypad.
					if(number!=0) {//add 100 to represent negative values unless they pressed 0
						number+=100;
					}
				}
				//Possible values for keyValue at this colrow are 0, 101-109.
			}
			if(ThreeAtATime) {
				for(int i=0;i<3;i++) {
					EnterValueNumber(number);
				}
			}
			else {
				EnterValueNumber(number);
			}
		}

		///<summary></summary>
		public string ComputeIndex(BleedingFlags bleedingFlags){
			if(this._idxExamSelected==-1){
				return "";
			}
			int counter=0;
			for(int section=0;section<4;section++){
				for(int x=1;x<1+3*16;x++){
					if((_perioCellArray[x,GetTableRow(_idxExamSelected,section,PerioSequenceType.Probing)].Bleeding 
						& bleedingFlags)>0)
					{
						counter++;
					}
				}
			}
			if(counter==0) {
				return (0).ToString("F0");
			}
			int unskippedTeeth=(32-_listSkippedTeeth.Count);
			if(unskippedTeeth==0) {
				return "";
			}
			return (100*counter/(unskippedTeeth*6)).ToString("F0");
		}

		///<summary>Returns a list of strings, each between "1" and "32" (or similar international #'s), representing the teeth with red values based on prefs.  The result can be used to print summary, or can be counted to show # of teeth.</summary>
		public List<string> CountTeeth(PerioSequenceType perioSequenceType){
			if(_idxExamSelected==-1){
				return new List<string>();
			}
			int prefVal=0;
			switch(perioSequenceType){
				case PerioSequenceType.Probing:
					prefVal=PrefC.GetInt(PrefName.PerioRedProb);
					break;
				case PerioSequenceType.MGJ:
					prefVal=PrefC.GetInt(PrefName.PerioRedMGJ);
					break;
				case PerioSequenceType.GingMargin:
					prefVal=PrefC.GetInt(PrefName.PerioRedGing);
					break;
				case PerioSequenceType.CAL:
					prefVal=PrefC.GetInt(PrefName.PerioRedCAL);
					break;
				case PerioSequenceType.Furcation:
					prefVal=PrefC.GetInt(PrefName.PerioRedFurc);
					break;
				case PerioSequenceType.Mobility:
					prefVal=PrefC.GetInt(PrefName.PerioRedMob);
					break;
				case PerioSequenceType.AttGing:
					prefVal=PerioMeasures.GetRedAttGing()??int.MinValue;//ODOPTS: PerioRedAttGing, at or below is red; no threshold counts no tooth
					break;
			}
			List<string> listStrings=new List<string>();
			string cellText="";
			int intTooth=0;
			int row=0;
			for(int section=0;section<4;section++){
				for(int x=1;x<1+3*16;x++){
					row=GetTableRow(_idxExamSelected,section,perioSequenceType);
					if(row==-1)
						continue;//eg MGJ or Mobility
					cellText=_perioCellArray[x,row].Text;
					if(cellText==null || cellText==""){
						continue;
					}
					bool isAtOrBelow=perioSequenceType.In(PerioSequenceType.MGJ,PerioSequenceType.AttGing);
					long value=PIn.Long(cellText);
					if(value>100) {//a margin above the enamel, as it is drawn: 103 is -3
						value=100-value;
					}
					if((isAtOrBelow && value<=prefVal)
						|| (!isAtOrBelow && value>=prefVal)){
						intTooth=(int)Math.Ceiling((double)x/3);
						if(section==2 || section==3){//if mand
							intTooth=33-intTooth;
						}
						if(!listStrings.Contains(Tooth.Display(intTooth.ToString()))){
							listStrings.Add(Tooth.Display(intTooth.ToString()));
						}
					}
				}
			}
			return listStrings;
		}

		///<summary>Uses this control to draw onto the specified graphics object (the printer).</summary>
		public void DrawChart(Graphics g) {
			PaintEventArgs e=new PaintEventArgs(g,ClientRectangle);
			g.Clear(Color.White);
			DrawBackground(e,_colorBackShort);
			DrawSkippedTeeth(e,_colorBackShort);
			//DrawSelectedTeeth(e);
			//DrawCurCell(e);
			DrawGridlines(e);
			DrawText(e);
		}

		public string GetCellText(int x,int y) {
			if(x==-1 || y==-1 || _perioCellArray[x,y].Text==null) {
				return "";
			}
			return _perioCellArray[x,y].Text;
		}

		public PerioCell GetCurrentCell() {
			if(ListColRowsSelected.IsNullOrEmpty()) {
				return new PerioCell();
			}
			return GetPerioCell(ListColRowsSelected[0],true);
		}

		///<summary>The untranslated label for the gingival margin rows of the displayed exam: Recession when the Perio Setup option is on and the exam
		///has no hyperplasia, otherwise Ging Marg (Open Dental 24.4).</summary>
		public string GetGingMarginTerm() {
			return PerioMeasures.GetGingMarginTerm(PerioMeasures.GetUseRecessionTerm(),HasHyperplasia());
		}
		
		public PerioCell GetPerioCellFromColRow(ColRow colRowSelected) {
			return GetPerioCell(colRowSelected,true);
		}

		///<summary>A rectangle that represents the drawn perio chart within the control itself, this changes based on zoom settings.</summary>
		public Rectangle GetRectangleBoundsShowing() {
			Rectangle rectangle=new Rectangle(new Point(0,0),new Size(_widthShowing+2,_heightShowing+2));//Add 2 pixels to the top and bottom for the border.
			return rectangle;
		}

		///<summary>Returns the section for the passed in tooth. The section is used to determine the Y position of a ColRow.</summary>
		public int GetSection(int intTooth,bool isFacial) {
			int section;
			if(intTooth<=16) {
				if(isFacial) {
					section=0;//0 = Maxillary Facial
				}
				else {//Lingual
					section=1;//1 = Maxillary Lingual
				}
			}
			else {//17-32
				if(isFacial) {
					section=3;//3 = Mandible Lingual
				}
				else {//Lingual
					section=2;//2 = Mandible Facial
				}
			}
			return section;
		}

		public PerioSequenceType GetSequenceForColRow(ColRow colRow) {
			return _perioSequenceTypeArray[GetSection(colRow.Row)][GetSectionRow(colRow.Row)];
		}

		///<summary>The table row of a sequence type in a section (0 maxillary facial, 1 maxillary lingual, 2 mandibular lingual, 3 mandibular facial;
		///see GetSection). For probing, the row of the selected exam. Returns -1 when the section has no such row, for example MGJ or auto Att Ging on
		///the maxillary lingual. Use this instead of fixed row numbers, which changed when the auto Att Ging rows were added.</summary>
		public int GetTableRowForSection(int section,PerioSequenceType perioSequenceType) {
			return GetTableRow(_idxExamSelected,section,perioSequenceType);
		}

		///<summary>True if any gingival margin of the displayed exam is hyperplasia (a coronal margin, entered with Ging Marg + or Ctrl+number).</summary>
		public bool HasHyperplasia() {
			if(_idxExamSelected==-1) {
				return false;
			}
			List<string> listGingMarginTexts=new List<string>();
			for(int section=0;section<4;section++) {
				int row=GetTableRow(_idxExamSelected,section,PerioSequenceType.GingMargin);
				if(row==-1) {
					continue;
				}
				for(int col=1;col<_perioCellArray.GetLength(0);col++) {
					listGingMarginTexts.Add(_perioCellArray[col,row].Text);
				}
			}
			return PerioMeasures.HasHyperplasia(listGingMarginTexts);
		}

		///<summary>The patient of the exams shown, whose implants are marked. Whoever makes the chart sets it: the patient in the main window can be
		///another one (a claim opened from a report). 0 (nobody) marks none.</summary>
		[Browsable(false)]
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public long PatNum {
			get {
				return _patNum;
			}
			set {
				_patNum=value;
				_listProcedures=null;
			}
		}

		///<summary>READS-CHART: the teeth with an implant that has not been removed, from the window that read them. Null: worked out from the patient's procedures.</summary>
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public IReadOnlyCollection<int> TeethWithImplant { get; set; }

		///<summary>READS-CHART: around each save of the chart itself; null for nothing.</summary>
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Func<IDisposable> FuncSaveScope { get; set; }

		///<summary>READS-CHART: after a save of the chart itself.</summary>
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Action ActionSaved { get; set; }

		///<summary>Saves a change of the exam's skipped teeth: those after it, and those shown before it. Returns those that are stored then, with what somebody else marked meanwhile.</summary>
		[DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
		public Func<long,List<int>,List<int>,List<int>> FuncSaveSkipped { get; set; }=PerioMeasures.ChangeSkipped;

		///<summary>Returns true if the tooth has an implant that has not been removed. An implant procedure whose graphics are hidden counts as
		///removed (Open Dental 24.4), so the tooth gets no "i" marker and is treated as missing again.</summary>
		public bool IsImplant(int intTooth) {
			if(_patNum==0) {
				return false;
			}
			if(TeethWithImplant!=null) {
				return TeethWithImplant.Contains(intTooth);
			}
			if(_listProcedures==null) {//Not initialized yet. Each Perio Chart that opens has its own, so a removal made since the last one is seen.
				_listProcedures=Procedures.Refresh(_patNum);
			}
			return PerioMeasures.IsImplantTooth(intTooth,_listProcedures,codeNum => ProcedureCodes.GetProcCode(codeNum));
		}

		///<summary>Loads data from the PerioMeasures lists into the visible grid.</summary>
		public void LoadData(bool selectCell=true){
			ClearDataArray();
			ForgetSteps();
			selectedTeeth=new ArrayList();
			_listSkippedTeeth=new List<int>();
			//reset the list of modified teeth
			ListPerioMeasureItemsChanged=new List<PerioMeasureItem>();
			if(_idxExamSelected==-1){
				return;
			}
			FillDates();
			ColRow colRowSelected;
			PerioCell perioCellSelected;
			//int examI=selectedExam;
			string cellText="";
			int cellBleed=0;
			//Without "Show previous exams" (26.2) only the selected exam is loaded, so the other rows get no grayed values of earlier exams either.
			int examIFirst=_showPreviousExams ? 0 : _idxExamSelected;
			for(int examI=examIFirst;examI<=_idxExamSelected;examI++){//exams, earliest through current
				for(int seqI=0;seqI<Enum.GetNames(typeof(PerioSequenceType)).Length;seqI++){//sequences
					if(seqI==(int)PerioSequenceType.AttGing) {
						continue;//auto Att Ging is calculated below from MGJ and probing, never loaded.
					}
					for(int toothI=1;toothI<33;toothI++){//measurements. Always 33 per sequence(0 is not used).
						long examNumSelected=ListPerioExams[examI].PerioExamNum;
						PerioSequenceType perioSequenceType=(PerioSequenceType)seqI;
						PerioMeasure perioMeasure=GetPerioMeasure(examNumSelected,perioSequenceType,toothI);
						if(perioMeasure==null){//.PerioMeasureNum==0)
							continue;//no measurement for this seq and tooth
						}
						for(int surfI=0;surfI<Enum.GetNames(typeof(PerioSurf)).Length;surfI++){//surfaces(6or7)
							if(seqI==(int)PerioSequenceType.SkipTooth){
								//There is nothing in the data array to fill because it is not user editable.
								if(surfI!=(int)PerioSurf.None){
									continue;
								}
								if(examI!=_idxExamSelected){//only mark skipped teeth for current exam
									continue;
								}
								if(perioMeasure.ToothValue==1){
									_listSkippedTeeth.Add(toothI);
								}
								continue;
							}
							if(seqI==(int)PerioSequenceType.Mobility){
								if(surfI!=(int)PerioSurf.None){
									continue;
								}
								colRowSelected=GetCell(examI,perioMeasure.SequenceType,toothI,PerioSurf.B);
								perioCellSelected=GetPerioCell(colRowSelected,setText:false);
								cellText=perioMeasure.ToothValue.ToString();
								if(cellText=="-1"){
									cellText="";
								}
								if(examI==_idxExamSelected) {
									perioCellSelected.Text=cellText;
									_perioCellArray[colRowSelected.Col,colRowSelected.Row]=perioCellSelected;
								}
								else {
									perioCellSelected.OldText=cellText;
									_perioCellArray[colRowSelected.Col,colRowSelected.Row]=perioCellSelected;
								}
								continue;
							}
							if(seqI==(int)PerioSequenceType.BleedSupPlaqCalc){
								if(surfI==(int)PerioSurf.None){
									continue;
								}
								colRowSelected=GetCell(examI,PerioSequenceType.Probing,toothI,(PerioSurf)surfI);
								if(colRowSelected.Col==-1 || colRowSelected.Row==-1)
									//if there are more exams than will fit.
									continue;
								switch(surfI){
									case (int)PerioSurf.B:
										cellBleed=perioMeasure.Bvalue;
										break;
									case (int)PerioSurf.DB:
										cellBleed=perioMeasure.DBvalue;
										break;
									case (int)PerioSurf.DL:
										cellBleed=perioMeasure.DLvalue;
										break;
									case (int)PerioSurf.L:
										cellBleed=perioMeasure.Lvalue;
										break;
									case (int)PerioSurf.MB:
										cellBleed=perioMeasure.MBvalue;
										break;
									case (int)PerioSurf.ML:
										cellBleed=perioMeasure.MLvalue;
										break;
								}
								perioCellSelected=GetPerioCell(colRowSelected,setText:false);
								if(cellBleed==-1) {//this shouldn't happen, but just in case
									cellBleed=0;
								}
								perioCellSelected.Bleeding=(BleedingFlags)cellBleed;
								_perioCellArray[colRowSelected.Col,colRowSelected.Row]=perioCellSelected;
								continue;
							}
							colRowSelected=GetCell(examI,perioMeasure.SequenceType,toothI,(PerioSurf)surfI);
							if(colRowSelected.Col==-1 || colRowSelected.Row==-1)
								//for instance, MGJ on Palatal doesn't exist.
								//also, on probing rows, if there are more exams than will fit.
								continue;
							switch(surfI){
								case (int)PerioSurf.B:
									cellText=perioMeasure.Bvalue.ToString();
									break;
								case (int)PerioSurf.DB:
									cellText=perioMeasure.DBvalue.ToString();
									break;
								case (int)PerioSurf.DL:
									cellText=perioMeasure.DLvalue.ToString();
									break;
								case (int)PerioSurf.L:
									cellText=perioMeasure.Lvalue.ToString();
									break;
								case (int)PerioSurf.MB:
									cellText=perioMeasure.MBvalue.ToString();
									break;
								case (int)PerioSurf.ML:
									cellText=perioMeasure.MLvalue.ToString();
									break;
							}//switch surfI
							perioCellSelected=GetPerioCell(colRowSelected,setText:false);
							if (cellText=="-1") {//seqI==2 means it is gingival margin.
								cellText="";
							}
							if(examI==_idxExamSelected) {
								perioCellSelected.Text=cellText;
								_perioCellArray[colRowSelected.Col,colRowSelected.Row]=perioCellSelected;
							}
							else {
								perioCellSelected.OldText=cellText;
								_perioCellArray[colRowSelected.Col,colRowSelected.Row]=perioCellSelected;
							}
							//calculate CAL. All ging will have been done before any probing.
							if(seqI==(int)PerioSequenceType.Probing){
								CalculateCAL(colRowSelected,alsoInvalidate:false);
								CalculateAttGing(colRowSelected,alsoInvalidate:false);//MGJ is also loaded before probing.
							}
						}//for surfI
					}//for toothI
				}//for seqI
			}//for examI
			RefreshGingMarginLabels(doInvalidate:false);
			//Start in the very first cell on the first tooth and loop through teeth until we come across one that is not missing.
			if(!selectCell){
				return;
			}
			ListColRowsSelected=new List<ColRow>(){new ColRow(1,GetTableRow(_idxExamSelected,0,PerioSequenceType.Probing))};
			EnumCurrentDirection_=EnumCurrentDirection.Left;//Always start looping to the left.
			DirectionChangedLeft?.Invoke(this,new EventArgs());
			if(_listSkippedTeeth.Count==32){
				return;
			}
			int intTooth=GetToothNumCur(GetSection(ListColRowsSelected[0].Row));
			while(_listSkippedTeeth.Contains(intTooth)){
				AdvanceCell();//Advance forward 3 times, since there are 3 measurements per tooth.
				AdvanceCell();
				AdvanceCell();
				intTooth=GetToothNumCur(GetSection(ListColRowsSelected[0].Row));
			}
		}

		///<summary>Labels the gingival margin rows with GetGingMarginTerm: Ging Marg, or Recession when that Perio Setup option is on and the displayed
		///exam has no hyperplasia. Raises GingMarginTermChanged when the label changes. Call it after the Perio Setup option changes.</summary>
		public void RefreshGingMarginLabels(bool doInvalidate=true) {
			string gingMarginTerm=GetGingMarginTerm();
			for(int section=0;section<4;section++) {
				int row=GetTableRow(_idxExamSelected,section,PerioSequenceType.GingMargin);
				if(row==-1) {
					continue;
				}
				_perioCellArray[0,row].Text=Lan.g(this,gingMarginTerm);
				if(doInvalidate && _rowPosArray!=null && _colPosArray!=null) {
					Invalidate(Rectangle.Ceiling(GetBounds(0,row)));
				}
			}
			if(gingMarginTerm==_gingMarginTerm) {
				return;
			}
			_gingMarginTerm=gingMarginTerm;
			GingMarginTermChanged?.Invoke(this,EventArgs.Empty);
		}

		///<summary>True when something was charted that is not in the database yet.</summary>
		public bool HasUnsavedReadings {
			get {
				return ListPerioMeasureItemsChanged!=null && ListPerioMeasureItemsChanged.Count>0;
			}
		}

		///<summary>The skipped teeth (1-32) of the exam shown.</summary>
		public List<int> GetSkippedTeeth() {
			return _listSkippedTeeth==null ? new List<int>() : _listSkippedTeeth.ToList();
		}

		///<summary>Saves the cur exam measurements to the db by looping through each tooth and deciding whether the data for that tooth has changed.  If so, it either updates or inserts a measurement.  It won't delete a measurement if all values for that tooth are cleared, but just sets that measurement to all -1's.
		///When another user changed or deleted the exam since it was loaded, nothing of theirs is written over: a new exam is made with everything shown, the readings, flags and skipped teeth, and the user is told.  perioExam then is that new exam, the lists are read again, and true is returned.</summary>
		public bool SaveCurExam(PerioExam perioExam) {
			if(!HasUnsavedReadings || _isSaving) {
				return false;//no changes. No need to insert/update periomeasures.
			}
			_isSaving=true;
			try {
				if(TrySaveChangedReadings(perioExam)) {
					return false;
				}
				SaveAsNewExam(perioExam,isChartKept:false);
				MsgBox.Show(this,"This perio exam has been altered by another user. A new exam has been created and saved.");
				return true;
			}
			finally {
				_isSaving=false;
			}
		}

		///<summary>The save while charting (PerioAutoSave): the same, without a message, and nothing on the chart changes.  When another user changed or deleted the exam, the new exam takes its place in ListPerioExams and theirs comes after it, so that the chart keeps its rows, cell and direction until it is loaded again.  isNewExamAllowed false: the user is in the middle of something; nothing is saved then, and Waiting is returned.</summary>
		public PerioAutoSaveResult AutoSaveCurExam(PerioExam perioExam,bool isNewExamAllowed) {
			if(!HasUnsavedReadings || _isSaving) {//_isSaving: a message of SaveCurExam is open
				return PerioAutoSaveResult.None;
			}
			_isSaving=true;
			try {
				if(TrySaveChangedReadings(perioExam,TimeoutAutoSave)) {
					return PerioAutoSaveResult.Saved;
				}
				if(!isNewExamAllowed) {
					return PerioAutoSaveResult.Waiting;
				}
				SaveAsNewExam(perioExam,isChartKept:true);
				return PerioAutoSaveResult.SavedAsNew;
			}
			finally {
				_isSaving=false;
			}
		}

		///<summary>MA-ROUTE-CHART: the save while charting holds the window no longer than this when the OpenPMS API does not answer; it is tried again.</summary>
		private static readonly TimeSpan TimeoutAutoSave=TimeSpan.FromSeconds(10);

		///<summary>False, with nothing saved, when another user changed or deleted the exam since it was loaded.</summary>
		private bool TrySaveChangedReadings(PerioExam perioExam,TimeSpan? timeout=null) {
			if(!ClinicalCalls.IsOn()) {
				if(IsAlteredByAnother(perioExam)) {
					return false;
				}
				SaveChangedReadings(perioExam);
				return true;
			}
			//MA-ROUTE-CHART: one request with the readings that changed; the API looks for a change of another user as it saves.
			List<PerioMeasure> listPerioMeasures=GetChangedReadings(perioExam);
			using IDisposable scope=FuncSaveScope?.Invoke();
			if(!PerioSaves.TrySaveReadings(perioExam,listPerioMeasures,timeout)) {
				return false;
			}
			for(int i=0;i<listPerioMeasures.Count;i++) {
				ListPerioMeasures.RemoveAll(x => x.PerioExamNum==perioExam.PerioExamNum && x.SequenceType==listPerioMeasures[i].SequenceType && x.IntTooth==listPerioMeasures[i].IntTooth);
				if(listPerioMeasures[i].SequenceType!=PerioSequenceType.Mobility || listPerioMeasures[i].ToothValue!=-1) {
					ListPerioMeasures.Add(listPerioMeasures[i]);
				}
			}
			ListPerioMeasureItemsChanged=new List<PerioMeasureItem>();
			ActionSaved?.Invoke();
			return true;
		}

		///<summary>What the chart shows for each reading that changed since the last save, as SaveChangedReadings stores it.</summary>
		private List<PerioMeasure> GetChangedReadings(PerioExam perioExam) {
			List<PerioMeasure> listPerioMeasures=ListPerioMeasureItemsChanged
				.Concat(ListPerioMeasureItemsChanged.FindAll(x => x.SeqType==PerioSequenceType.Probing).Select(x => new PerioMeasureItem(PerioSequenceType.BleedSupPlaqCalc,x.ToothNum)))
				.Distinct().Where(x => !PerioMeasures.IsCalculatedSequence(x.SeqType) && x.SeqType!=PerioSequenceType.SkipTooth)
				.Select(x => new PerioMeasure { PerioExamNum=perioExam.PerioExamNum,SequenceType=x.SeqType,IntTooth=x.ToothNum }).ToList();
			listPerioMeasures.ForEach(FillWithReadingsShown);
			return listPerioMeasures;
		}

		private static bool IsAlteredByAnother(PerioExam perioExam) {
			PerioExam perioExamFromDb=PerioExams.GetOnePerioExam(perioExam.PerioExamNum);
			return perioExamFromDb==null || perioExam.DateTMeasureEdit!=perioExamFromDb.DateTMeasureEdit;
		}

		///<summary>Now, in whole seconds as the database keeps it, and always later than the exam's last time, so that every save can be told from the one before.</summary>
		private static DateTime GetNextMeasureEditTime(DateTime dateTMeasureEdit) {
			DateTime dateTimeNow=MiscData.GetNowDateTime();
			dateTimeNow=dateTimeNow.AddTicks(-(dateTimeNow.Ticks%TimeSpan.TicksPerSecond));
			return dateTimeNow>dateTMeasureEdit ? dateTimeNow : dateTMeasureEdit.AddSeconds(1);
		}

		private void SaveChangedReadings(PerioExam perioExam) {
			//Only the time: another user may have changed the note, the date or the provider, which is no reason for a new exam.
			PerioExam perioExamNew=perioExam.Copy();
			perioExamNew.DateTMeasureEdit=GetNextMeasureEditTime(perioExam.DateTMeasureEdit);
			PerioExams.Update(perioExamNew,perioExam);
			perioExam.DateTMeasureEdit=perioExamNew.DateTMeasureEdit;
			//If a tooth is marked as BleedSupPlaqCalc, it will only have a PerioSequence.Probing entry in HasChanged.	
			//We need to add a HasChanged entry for BleedSupPlaqCalc as well.
			List<PerioMeasureItem> listPerioMeasureItems=ListPerioMeasureItemsChanged.ToList();
			listPerioMeasureItems.AddRange(ListPerioMeasureItemsChanged.FindAll(x => x.SeqType==PerioSequenceType.Probing)
				.Select(x => new PerioMeasureItem(PerioSequenceType.BleedSupPlaqCalc,x.ToothNum)));
			//In case a tooth was toggled multiple times
			listPerioMeasureItems=listPerioMeasureItems.Distinct().ToList();
			for(int i=0;i<listPerioMeasureItems.Count;i++){
				PerioSequenceType perioSequenceType=listPerioMeasureItems[i].SeqType;
				if(PerioMeasures.IsCalculatedSequence(perioSequenceType) || perioSequenceType==PerioSequenceType.SkipTooth) {
					continue;//auto CAL and auto Att Ging are never saved, and skipped teeth only when the user marks them.
				}
				int toothI=listPerioMeasureItems[i].ToothNum;
				PerioMeasure perioMeasure=GetPerioMeasure(perioExam.PerioExamNum,perioSequenceType,toothI);
				bool isInDb=perioMeasure!=null;
				if(!isInDb) {
					perioMeasure=new PerioMeasure();
					perioMeasure.PerioExamNum=perioExam.PerioExamNum;
					perioMeasure.SequenceType=perioSequenceType;
					perioMeasure.IntTooth=toothI;
				}
				FillWithReadingsShown(perioMeasure);
				//then to the database, and to the list, so that the next save knows what is there
				if(perioSequenceType==PerioSequenceType.Mobility && perioMeasure.ToothValue==-1) {//-1 is an invalid value for mobility, keep Db bloat down
					if(isInDb) {
						PerioMeasures.Delete(perioMeasure);
						ListPerioMeasures.Remove(perioMeasure);
					}
				}
				else if(isInDb) {
					PerioMeasures.Update(perioMeasure);
				}
				else {
					PerioMeasures.Insert(perioMeasure);
					ListPerioMeasures.Add(perioMeasure);
				}
			}
			ListPerioMeasureItemsChanged=new List<PerioMeasureItem>();
		}

		///<summary>Makes a new exam of perioExam's date, provider and note with everything the chart shows for the exam selected.  Then perioExam is that exam.  isChartKept: see AutoSaveCurExam; otherwise the lists are read again, and the caller loads the chart.</summary>
		private void SaveAsNewExam(PerioExam perioExam,bool isChartKept) {
			if(_perioExamNumUnfinished!=0) {
				PerioExams.Delete(new PerioExam { PerioExamNum=_perioExamNumUnfinished });
				_perioExamNumUnfinished=0;
			}
			using IDisposable scope=FuncSaveScope?.Invoke();
			PerioExam perioExamNew=perioExam.Copy();
			perioExamNew.PerioExamNum=0;
			List<PerioExam> listPerioExams;
			List<PerioMeasure> listPerioMeasures;
			try {
				if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: one save; sent again after a lost answer it makes no second exam
					PerioSaves.Create(perioExam,perioExamNew,PerioSaves.KindNew,GetSkippedTeeth(),GetReadingsShown(0));
				}
				else {
					PerioExams.Insert(perioExamNew);
					PerioMeasures.InsertMany(GetReadingsShown(perioExamNew.PerioExamNum));
					PerioMeasures.SetSkipped(perioExamNew.PerioExamNum,GetSkippedTeeth());
					perioExamNew=PerioExams.GetOnePerioExam(perioExamNew.PerioExamNum);//the insert sets the server's time
				}
				if(isChartKept) {
					listPerioExams=ListPerioExams.ToList();
					listPerioExams[_idxExamSelected]=perioExam;
					listPerioMeasures=ListPerioMeasures.FindAll(x => x.PerioExamNum!=perioExam.PerioExamNum);
					listPerioMeasures.AddRange(PerioMeasures.GetAllForExam(perioExamNew.PerioExamNum));
					PerioExam perioExamTheirs=PerioExams.GetOnePerioExam(perioExam.PerioExamNum);
					if(perioExamTheirs!=null) {
						listPerioExams.Insert(_idxExamSelected+1,perioExamTheirs);
						listPerioMeasures.AddRange(PerioMeasures.GetAllForExam(perioExamTheirs.PerioExamNum));
					}
				}
				else {
					listPerioExams=PerioExams.Refresh(perioExam.PatNum);
					listPerioMeasures=PerioMeasures.GetForPatient(perioExam.PatNum);
				}
				if(!ClinicalCalls.IsOn()) {//else the API writes it
					SecurityLogs.MakeLogEntry(EnumPermType.PerioEdit,perioExam.PatNum,"Perio exam created");
				}
			}
			catch {
				_perioExamNumUnfinished=perioExamNew==null ? 0 : perioExamNew.PerioExamNum;
				throw;
			}
			perioExam.PerioExamNum=perioExamNew.PerioExamNum;
			perioExam.DateTMeasureEdit=perioExamNew.DateTMeasureEdit;
			ListPerioMeasureItemsChanged=new List<PerioMeasureItem>();
			ListPerioExams=listPerioExams;
			ListPerioMeasures=listPerioMeasures;
			ActionSaved?.Invoke();
		}

		///<summary>Rows for the given exam with every reading and flag the chart shows for the exam selected.  None for a tooth without any.</summary>
		private List<PerioMeasure> GetReadingsShown(long perioExamNum) {
			List<PerioMeasure> listPerioMeasures=new List<PerioMeasure>();
			foreach(PerioSequenceType perioSequenceType in Enum.GetValues(typeof(PerioSequenceType))) {
				if(PerioMeasures.IsCalculatedSequence(perioSequenceType) || perioSequenceType==PerioSequenceType.SkipTooth) {
					continue;
				}
				int valueNone=perioSequenceType==PerioSequenceType.BleedSupPlaqCalc ? 0 : -1;
				for(int intTooth=1;intTooth<=32;intTooth++) {
					PerioMeasure perioMeasure=new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=perioSequenceType,IntTooth=intTooth };
					FillWithReadingsShown(perioMeasure);
					if(perioMeasure.ToothValue!=-1 || new[] { perioMeasure.MBvalue,perioMeasure.Bvalue,perioMeasure.DBvalue,perioMeasure.MLvalue,perioMeasure.Lvalue,
						perioMeasure.DLvalue }.Any(x => x!=valueNone && x!=-1))
					{
						listPerioMeasures.Add(perioMeasure);
					}
				}
			}
			return listPerioMeasures;
		}

		///<summary>Sets the values to what the chart shows for the exam selected, by the row's sequence type and tooth.</summary>
		private void FillWithReadingsShown(PerioMeasure perioMeasure) {
			PerioSequenceType perioSequenceType=perioMeasure.SequenceType;
			int toothI=perioMeasure.IntTooth;
			if(perioSequenceType==PerioSequenceType.Mobility){
				perioMeasure.MBvalue=-1;
				perioMeasure.Bvalue=-1;
				perioMeasure.DBvalue=-1;
				perioMeasure.MLvalue=-1;
				perioMeasure.Lvalue=-1;
				perioMeasure.DLvalue=-1;
				perioMeasure.ToothValue=GetCellValue(_idxExamSelected,perioSequenceType,toothI,PerioSurf.B);
				return;
			}
			perioMeasure.ToothValue=-1;
			Func<PerioSurf,int> funcGetValue=x => GetCellValue(_idxExamSelected,perioSequenceType,toothI,x);
			if(perioSequenceType==PerioSequenceType.BleedSupPlaqCalc){
				funcGetValue=x => GetCellBleedValue(_idxExamSelected,toothI,x);
			}
			perioMeasure.MBvalue=funcGetValue(PerioSurf.MB);
			perioMeasure.Bvalue=funcGetValue(PerioSurf.B);
			perioMeasure.DBvalue=funcGetValue(PerioSurf.DB);
			perioMeasure.MLvalue=funcGetValue(PerioSurf.ML);
			perioMeasure.Lvalue=funcGetValue(PerioSurf.L);
			perioMeasure.DLvalue=funcGetValue(PerioSurf.DL);
		}
 
		///<summary>Sets a mark for the the CurCell for the type passed in. Make sure to set the CurCell to the colrow you want to mark before you call this method. </summary>
		public void SetBleedingFlagForColRow(ColRow colRow,BleedingFlags bleedingFlags) {
			if(colRow.Col==-1) {
				return;
			}
			PerioCell perioCell=GetPerioCell(colRow,false);
			perioCell.Bleeding^=bleedingFlags;
			_perioCellArray[colRow.Col,colRow.Row]=perioCell;
			Invalidate(Rectangle.Ceiling(GetBounds(colRow.Col,colRow.Row)));
			SetHasChanged(colRow.Col,colRow.Row);
		}

		///<summary>Sets the user editable colors</summary>
		public void SetColors(){
			if(Defs.GetDictIsNull()) {
				_colorBlood=Color.FromArgb(240,20,20);
				_colorSuppuration=Color.FromArgb(255,160,0);
				_colorPlaque=Color.FromArgb(240,20,20);
				_colorCalc=Color.FromArgb(255,160,0);
			}
			else {
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.MiscColors);
				_colorBlood=listDefs[(int)DefCatMiscColors.PerioBleeding].ItemColor;
				_colorSuppuration=listDefs[(int)DefCatMiscColors.PerioSuppuration].ItemColor;
				_colorPlaque=listDefs[(int)DefCatMiscColors.PerioPlaque].ItemColor;
				_colorCalc=listDefs[(int)DefCatMiscColors.PerioCalculus].ItemColor;
			}
		}

		///<summary>Changes the cell that the cursor is in.</summary>
		public void SetNewCell(int x,int y){
			//MessageBox.Show(x.ToString()+","+y.ToString());
			RectangleF rectangleFOld=new Rectangle(0,0,0,0);
			bool invalidateOld=false;
			if(!ListColRowsSelected.IsNullOrEmpty()){
				rectangleFOld=GetBounds(ListColRowsSelected[0].Col,ListColRowsSelected[0].Row);
				invalidateOld=true;
			}
			ListColRowsSelected=new List<ColRow>(){new ColRow(x,y)};
			if(x==-1) {
				ListColRowsSelected=new List<ColRow>();
			}
			if(invalidateOld){
				Invalidate(Rectangle.Ceiling(rectangleFOld));
			}
			Invalidate(Rectangle.Ceiling(GetBounds(ListColRowsSelected[0].Col,ListColRowsSelected[0].Row)));
		}

		///<summary>The check box of the Perio Chart before Open Dental 26.2: true hides the probing rows of earlier exams, false shows them. The grayed
		///values of earlier exams in the other rows show either way, as they did then. Same as SetShowPrevious(true,!showCurrentExamOnly). Set it
		///before LoadData.</summary>
		public void SetShowCurrentExamOnly(bool showCurrentExamOnly) {
			SetShowPrevious(showPreviousExams:true,showPreviousProbing:!showCurrentExamOnly);
		}

		///<summary>The two settings of Open Dental 26.2. showPreviousExams false ("Show previous exams" unchecked) shows only the selected exam's
		///values, probing and non-probing. showPreviousProbing false ("Show previous probing values" unchecked) hides the probing rows of earlier
		///exams but keeps their grayed values in the other rows; it only counts while showPreviousExams is true. Set them before LoadData.</summary>
		public void SetShowPrevious(bool showPreviousExams,bool showPreviousProbing) {
			_showPreviousExams=showPreviousExams;
			_showPreviousProbing=showPreviousProbing;
			SetOffsetExam();
		}

		///<summary>True if any tooth is selected (its number clicked), for SkipTeeth or for adding flags to every site of the selected teeth.</summary>
		public bool HasSelectedTeeth() {
			return selectedTeeth!=null && selectedTeeth.Count>0;
		}

		///<summary>The selected teeth (1-32), in the order they were clicked.</summary>
		public List<int> GetSelectedTeeth() {
			if(selectedTeeth==null) {
				return new List<int>();
			}
			return selectedTeeth.Cast<int>().ToList();
		}

		///<summary>Open Dental 26.2: adds a flag (bleeding, suppuration, plaque or calculus; several may be combined) to all six probing sites of every
		///selected tooth on the selected exam. If every one of those sites already has it, removes it from all of them instead, so a second click
		///takes back the first. Skipped teeth are left out: a flag goes on a skipped tooth only by clicking its gray cell. The selection stays, so
		///more flags can be added to the same teeth. Returns the number of sites changed.</summary>
		public int ToggleFlagOnSelectedTeeth(BleedingFlags bleedingFlags) {
			if(!AllowPerioEdit || _idxExamSelected==-1 || bleedingFlags==BleedingFlags.None || !HasSelectedTeeth()) {
				return 0;
			}
			List<ColRow> listColRows=new List<ColRow>();
			List<int> listTeeth=GetSelectedTeeth();
			for(int i=0;i<listTeeth.Count;i++) {
				if(_listSkippedTeeth.Contains(listTeeth[i])) {
					continue;
				}
				listColRows.AddRange(GetProbingColRowsForTooth(listTeeth[i]));
			}
			List<BleedingFlags> listBleedingFlagsSites=listColRows.Select(x => _perioCellArray[x.Col,x.Row].Bleeding).ToList();
			bool doRemove=PerioMeasures.IsFlagOnEverySite(listBleedingFlagsSites,bleedingFlags);
			int countChanged=0;
			for(int i=0;i<listColRows.Count;i++) {
				PerioCell perioCell=_perioCellArray[listColRows[i].Col,listColRows[i].Row];
				BleedingFlags bleedingFlagsNew=PerioMeasures.GetBleedingWithFlag(perioCell.Bleeding,bleedingFlags,doRemove);
				if(bleedingFlagsNew==perioCell.Bleeding) {
					continue;
				}
				perioCell.Bleeding=bleedingFlagsNew;
				_perioCellArray[listColRows[i].Col,listColRows[i].Row]=perioCell;
				SetHasChanged(listColRows[i].Col,listColRows[i].Row);
				if(_rowPosArray!=null && _colPosArray!=null) {
					Invalidate(Rectangle.Ceiling(GetBounds(listColRows[i].Col,listColRows[i].Row)));
				}
				countChanged++;
			}
			return countChanged;
		}

		///<summary></summary>
		public void ToggleSkip(long perioExamNum) {
			if(selectedTeeth.Count==0){
				MessageBox.Show(Lan.g(this,"Please select teeth first."));
				return;
			}
			List<int> listSkippedTeeth=_listSkippedTeeth.ToList();
			foreach(int intTooth in selectedTeeth) {
				if(listSkippedTeeth.RemoveAll(x => x==intTooth)==0) {//tooth was not already marked skipped
					listSkippedTeeth.Add(intTooth);
				}
			}
			if(!ClinicalL.TrySave(() => listSkippedTeeth=FuncSaveSkipped(perioExamNum,listSkippedTeeth,_listSkippedTeeth.ToList()))) {//MA-ROUTE-CHART
				return;
			}
			_listSkippedTeeth=listSkippedTeeth;
			selectedTeeth=new ArrayList();
			Invalidate();
			OptionChosen?.Invoke(this,EventArgs.Empty);//SCRIBE-5b: no cell was chosen
		}
		#endregion Methods - public

		#region Methods - private
		///<summary>setDirection is false for the arrow keys, which never change the direction (25.4).</summary>
		private void AdvanceCell(bool isReverse=false,bool setDirection=true){
			if(ListColRowsSelected.Count>1) {
				return;//Don't advance when multiple ColRows are selected
			}
			int sectionFrom=GetSection(ListColRowsSelected[0].Row);
			ColRow colRowToSet=TryFindNextCell(ListColRowsSelected[0],isReverse,setDirection);
			if(colRowToSet==null) {
				return;
			}
			SetNewCell(colRowToSet.Col,colRowToSet.Row);
			AfterAdvanceDirection(sectionFrom,setDirection);//ContrPerio.Direction.cs
		}

		///<summary>The flag a letter enters (b, s, p or c), or None for any other letter.</summary>
		private static BleedingFlags GetBleedingFlagForLetter(string letter) {
			switch(letter) {
				case "b":
					return BleedingFlags.Blood;
				case "s":
					return BleedingFlags.Suppuration;
				case "p":
					return BleedingFlags.Plaque;
				case "c":
					return BleedingFlags.Calculus;
				default:
					return BleedingFlags.None;
			}
		}

		///<summary>The six probing cells of the tooth on the selected exam: three facial, three lingual.</summary>
		private List<ColRow> GetProbingColRowsForTooth(int intTooth) {
			List<ColRow> listColRows=new List<ColRow>();
			foreach(PerioSurf perioSurf in new[] { PerioSurf.MB,PerioSurf.B,PerioSurf.DB,PerioSurf.ML,PerioSurf.L,PerioSurf.DL }) {
				ColRow colRow=GetCell(_idxExamSelected,PerioSequenceType.Probing,intTooth,perioSurf);
				if(colRow.Col<1 || colRow.Row<0) {
					continue;
				}
				listColRows.Add(colRow);
			}
			return listColRows;
		}

		///<summary>True if the cell can take data by mouse: the selected exam's probing row, Mobility (middle cell of a tooth only), Furc, Ging Marg and
		///MGJ. Never the auto CAL and auto Att Ging rows, the probing rows of earlier exams, the tooth numbers or the date column.</summary>
		private bool IsEditableCell(ColRow colRow) {
			if(colRow.Col<1 || colRow.Row<0) {
				return false;
			}
			int section=GetSection(colRow.Row);
			int sectRowIdx=GetSectionRow(colRow.Row);
			if(section==-1 || sectRowIdx<0 || sectRowIdx>=_perioSequenceTypeArray[section].Length) {
				return false;//a tooth number row
			}
			PerioSequenceType perioSequenceType=_perioSequenceTypeArray[section][sectRowIdx];
			if(perioSequenceType==PerioSequenceType.Probing) {
				return _idxExamSelected-_offsetExam//correct for offset
					+_perioSequenceTypeArray[section].Length-_rowsProbing6//plus non-probing rows
					==sectRowIdx;
			}
			if(perioSequenceType==PerioSequenceType.Mobility) {
				return Math.IEEERemainder(((double)colRow.Col+1),3)==0;//{2,5,8,11...}: the middle (B) cell of the tooth
			}
			return !PerioMeasures.IsCalculatedSequence(perioSequenceType);
		}

		private void CalculateCAL(ColRow colRowProbingCell,bool alsoInvalidate){
			ColRow colRowCalLoc=new ColRow(colRowProbingCell.Col,GetTableRow
				(_idxExamSelected,GetSection(colRowProbingCell.Row),PerioSequenceType.CAL));
			ColRow colRowGingLoc=new ColRow(colRowProbingCell.Col,GetTableRow
				(_idxExamSelected,GetSection(colRowProbingCell.Row),PerioSequenceType.GingMargin));
			//PerioCell calCell=DataArray[calLoc.Col,calLoc.Row];
			if(_perioCellArray[colRowProbingCell.Col,colRowProbingCell.Row].Text==null 
				|| _perioCellArray[colRowProbingCell.Col,colRowProbingCell.Row].Text==""
				|| _perioCellArray[colRowGingLoc.Col,colRowGingLoc.Row].Text==null 
				|| _perioCellArray[colRowGingLoc.Col,colRowGingLoc.Row].Text=="")
			{
				_perioCellArray[colRowCalLoc.Col,colRowCalLoc.Row].Text="";
				if(alsoInvalidate){
					Invalidate(Rectangle.Ceiling(GetBounds(colRowCalLoc.Col,colRowCalLoc.Row)));
				}
				return;
			}
			int probValue=PIn.Int(_perioCellArray[colRowProbingCell.Col,colRowProbingCell.Row].Text);
			int gingValue=PIn.Int(_perioCellArray[colRowGingLoc.Col,colRowGingLoc.Row].Text);
			if(gingValue>100) {
				gingValue=100-gingValue;
			}
			_perioCellArray[colRowCalLoc.Col,colRowCalLoc.Row].Text=(gingValue+probValue).ToString();
			if(alsoInvalidate){
				Invalidate(Rectangle.Ceiling(GetBounds(colRowCalLoc.Col,colRowCalLoc.Row)));
			}
		}

		///<summary>Fills the auto Att Ging cell (Open Dental 24.4) at the site of the probing cell: MGJ minus probing depth of the current exam, blank
		///when either is blank. Sections without an MGJ row (maxillary lingual) have no auto Att Ging row. Like auto CAL it is only displayed, never
		///saved, and older exams are not shown in it.</summary>
		private void CalculateAttGing(ColRow colRowProbingCell,bool alsoInvalidate){
			int section=GetSection(colRowProbingCell.Row);
			if(section==-1 || colRowProbingCell.Col<1) {
				return;
			}
			int rowAttGing=GetTableRow(_idxExamSelected,section,PerioSequenceType.AttGing);
			int rowMGJ=GetTableRow(_idxExamSelected,section,PerioSequenceType.MGJ);
			if(rowAttGing==-1 || rowMGJ==-1) {
				return;
			}
			int col=colRowProbingCell.Col;
			_perioCellArray[col,rowAttGing].Text=PerioMeasures.GetAttachedGingivaText(_perioCellArray[col,rowMGJ].Text,
				_perioCellArray[col,colRowProbingCell.Row].Text);
			if(alsoInvalidate){
				Invalidate(Rectangle.Ceiling(GetBounds(col,rowAttGing)));
			}
		}

		private void ClearDataArray(){
			//MessageBox.Show("clearing");
			_perioCellArray=new PerioCell[49,_perioSequenceTypeArray[0].Length+_perioSequenceTypeArray[1].Length
				+_perioSequenceTypeArray[2].Length+_perioSequenceTypeArray[3].Length+2];//the 2 is for the tooth cells.
			//int curX=0;
			int y=0;
			for(int section=0;section<4;section++){
				for(int i=0;i<_perioSequenceTypeArray[section].Length;i++){
					y=GetTableRow(section,i);
					switch(_perioSequenceTypeArray[section][i]){
						case PerioSequenceType.Mobility:
							_perioCellArray[0,y].Text=Lan.g(this,"Mobility");
							break;
						case PerioSequenceType.Furcation:
							_perioCellArray[0,y].Text=Lan.g(this,"Furc");
							break;
						case PerioSequenceType.CAL:
							_perioCellArray[0,y].Text=Lan.g(this,"auto CAL");
							break;
						case PerioSequenceType.GingMargin:
							//Ging Marg, or Recession (24.4). LoadData relabels the row once it knows whether the exam has hyperplasia.
							_perioCellArray[0,y].Text=Lan.g(this,PerioMeasures.GetGingMarginTerm(PerioMeasures.GetUseRecessionTerm(),hasHyperplasia:false));
							break;
						case PerioSequenceType.MGJ:
							_perioCellArray[0,y].Text=Lan.g(this,"MGJ");
							break;
						case PerioSequenceType.AttGing:
							_perioCellArray[0,y].Text=Lan.g(this,"auto Att Ging");
							break;
						case PerioSequenceType.Probing:
							break;
						default:
							MessageBox.Show("Error in FillDataArray");
							break;
					}
				}
			}
			//draw tooth numbers
			y=GetTableRow(getMaxillary:true);
			try{
				for(int i=1;i<=16;i++){
					_perioCellArray[3*i-1,y].Text=Tooth.Display(i.ToString());
					if(IsImplant(i)) {
						_perioCellArray[3*i-1,y].Text+="i";
					}
				}
				y=GetTableRow(getMaxillary:false);
				for(int i=1;i<=16;i++){
					_perioCellArray[3*i-1,y].Text=Tooth.Display((33-i).ToString());
					if(IsImplant(33-i)) {
						_perioCellArray[3*i-1,y].Text+="i";
					}
				}
			}
			catch{
				//won't work in design mode
			}
		}

		private void ClearValue(){
			//MessageBox.Show(DataArray.GetLength(0).ToString());
			//MessageBox.Show(DataArray.GetLength(1).ToString());
			for(int i=0;i<ListColRowsSelected.Count;i++) {
				PerioCell perioCell=_perioCellArray[ListColRowsSelected[i].Col,ListColRowsSelected[i].Row];
				perioCell.Text="";
				_perioCellArray[ListColRowsSelected[i].Col,ListColRowsSelected[i].Row]=perioCell;
				SetHasChanged(ListColRowsSelected[i].Col,ListColRowsSelected[i].Row);
				Invalidate(Rectangle.Ceiling(GetBounds(ListColRowsSelected[i].Col,ListColRowsSelected[i].Row)));
				if(_perioSequenceTypeArray[GetSection(ListColRowsSelected[i].Row)][GetSectionRow(ListColRowsSelected[i].Row)]==PerioSequenceType.Probing){ 
					CalculateCAL(ListColRowsSelected[i],alsoInvalidate:true);
					CalculateAttGing(ListColRowsSelected[i],alsoInvalidate:true);
				}
				else if(_perioSequenceTypeArray[GetSection(ListColRowsSelected[i].Row)][GetSectionRow(ListColRowsSelected[i].Row)]==PerioSequenceType.GingMargin){
					CalculateCAL(new ColRow(ListColRowsSelected[i].Col,GetTableRow
						(_idxExamSelected,GetSection(ListColRowsSelected[i].Row),PerioSequenceType.Probing)),alsoInvalidate:true);
					RefreshGingMarginLabels();//clearing the last hyperplasia can bring back the Recession label
				}
				else if(_perioSequenceTypeArray[GetSection(ListColRowsSelected[i].Row)][GetSectionRow(ListColRowsSelected[i].Row)]==PerioSequenceType.MGJ){
					CalculateAttGing(new ColRow(ListColRowsSelected[i].Col,GetTableRow
						(_idxExamSelected,GetSection(ListColRowsSelected[i].Row),PerioSequenceType.Probing)),alsoInvalidate:true);
				}
			}
		}

		///<summary>Only valid values are b,s,p,c,j,g,f,m,and period (.)</summary>
		private void EnterValueLetter(string letter){
			if(ListColRowsSelected.IsNullOrEmpty()) {
				return;
			}
			if(letter !="b" && letter !="s" && letter !="p" && letter !="c" && letter !="j" && letter !="g" && letter !="f" && letter !="m" && letter !="."){
				MessageBox.Show("Only b,s,p,c,j,g,f,m,and period (.) are allowed");//just for debugging
				//Any changes here should also be changed in ContrPerio.OnKeyDown and FormPerio.FormPerio_ChangeTitle
				return;
			}
			if(letter=="b" || letter=="s" || letter=="p" || letter=="c") {
				bool hasText=false;
				for(int k=0;k<ListColRowsSelected.Count;k++) {
					if(ListColRowsSelected.Count>1 && GetSequenceForColRow(ListColRowsSelected[k])!=PerioSequenceType.Probing) {
						continue;//flags belong to probing sites; several Furc, Ging Marg, MGJ or Mobility cells (26.2) take none
					}
					PerioCell perioCell=GetPerioCell(ListColRowsSelected[k],false);
					bool isSkippedTooth=_listSkippedTeeth.Contains(perioCell.ToothNum);
					if(ThreeAtATime){
						//don't backup
					}
					else if(perioCell.Text!=null && perioCell.Text!=""){
						hasText=true;
						//so enter value for current cell
					}
					else if(isSkippedTooth) {
						//The only way to get to a skipped tooth is to click on it.
						//This means there should be less automation.
						//Always put bleeding points, etc., on the current position.
						//Bleeding points don't cause advance anyway, whether on skipped tooth or not.
						hasText=true;
					}
					else {
						hasText=false;
						ColRow colRowBefore=ListColRowsSelected[k];
						AdvanceCell(isReverse:true);//so backup
						perioCell=_perioCellArray[ListColRowsSelected[k].Col,ListColRowsSelected[k].Row];
						if(ListColRowsSelected[k].Col==colRowBefore.Col && ListColRowsSelected[k].Row==colRowBefore.Row) {//the first place of all: there is none before it
							hasText=true;
						}
						else if(perioCell.Text==null || perioCell.Text=="") {//the previous cell is also empty
							hasText=true;//treat it like a cell with text
							AdvanceCell();//go forward again
							perioCell=_perioCellArray[ListColRowsSelected[k].Col,ListColRowsSelected[k].Row];
						}
						//enter value, then advance.
					}
					if(letter=="b"){
						if((perioCell.Bleeding & BleedingFlags.Blood)==0)//if it was off
							perioCell.Bleeding=perioCell.Bleeding | BleedingFlags.Blood;//turn it on
						else//if it was on
							perioCell.Bleeding=perioCell.Bleeding & ~BleedingFlags.Blood; //turn it off
					}
					if(letter=="s"){
						if((perioCell.Bleeding & BleedingFlags.Suppuration)==0)
							perioCell.Bleeding=perioCell.Bleeding | BleedingFlags.Suppuration;
						else
							perioCell.Bleeding=perioCell.Bleeding & ~BleedingFlags.Suppuration;
					}
					if(letter=="p"){
						if((perioCell.Bleeding & BleedingFlags.Plaque)==0)
							perioCell.Bleeding=perioCell.Bleeding | BleedingFlags.Plaque;
						else
							perioCell.Bleeding=perioCell.Bleeding & ~BleedingFlags.Plaque;
					}
					if(letter=="c"){
						if((perioCell.Bleeding & BleedingFlags.Calculus)==0)
							perioCell.Bleeding=perioCell.Bleeding | BleedingFlags.Calculus;
						else
							perioCell.Bleeding=perioCell.Bleeding & ~BleedingFlags.Calculus;
					}
					_perioCellArray[ListColRowsSelected[k].Col,ListColRowsSelected[k].Row]=perioCell;
					Invalidate(Rectangle.Ceiling(GetBounds(ListColRowsSelected[k].Col,ListColRowsSelected[k].Row)));
					SetHasChanged(ListColRowsSelected[k].Col,ListColRowsSelected[k].Row);
				}
				if(ThreeAtATime){
					AdvanceCell();
				}
				else if(!hasText){
					AdvanceCell();//to return to original location
				}
				return;
			}
			if(ListColRowsSelected.Count>1) {
				//Don't do anything beyond this point when there are multiple ColRows selected.
				return;
			}
			//From here down, other row types besides probing depths
			int section=GetSection(ListColRowsSelected[0].Row);
			for(int i=0;i<_rowPosArray.Length;i++) {
				int idxSectRow=GetSectionRow(i);
				if(GetSection(i)!=section) {
					continue;
				}
				if(letter=="j") {
					if(_perioSequenceTypeArray[section][idxSectRow]==PerioSequenceType.MGJ) {
						SetNewCell(ListColRowsSelected[0].Col,i);
						Focus();
						return;
					}
				}
				if(letter=="g") {
					if(_perioSequenceTypeArray[section][idxSectRow]==PerioSequenceType.GingMargin) {
						SetNewCell(ListColRowsSelected[0].Col,i);
						Focus();
						return;
					}
				}
				if(letter=="f") {
					if(_perioSequenceTypeArray[section][idxSectRow]==PerioSequenceType.Furcation) {
						SetNewCell(ListColRowsSelected[0].Col,i);
						Focus();
						return;
					}
				}
				if(letter=="m") {
					int colSelected=ListColRowsSelected[0].Col;
					int colLeft=colSelected-1;
					int colRight=colSelected+1;
					if(Math.IEEERemainder(((double)colLeft+1),3)==0) {//Currently on the right col of tooth and need to go to the left to get to the middle
						colSelected=colLeft;
					}
					else if(Math.IEEERemainder(((double)colRight+1),3)==0) {//Currently on the left col of tooth and need to go to the right to get to the middle
						colSelected=colRight;
					}
					if(_perioSequenceTypeArray[section][idxSectRow]==PerioSequenceType.Mobility) {
						SetNewCell(colSelected,i);
						Focus();
						return;
					}
				}
				if(letter==".") {
					if(_perioSequenceTypeArray[section][idxSectRow]==PerioSequenceType.Probing) {
						if(_idxExamSelected-_offsetExam//correct for offset
							+_perioSequenceTypeArray[section].Length-_rowsProbing6//plus non-probing rows
							!=idxSectRow)
						{//not the probing row of current perio exam
							continue;
						}
						SetNewCell(ListColRowsSelected[0].Col,i);
						Focus();
						return;
					}
				}
			}
		}

		///<summary>Only valid values are numbers 0-19, and 101-109. Validation should be done before sending here.</summary>
		private void EnterValueNumber(int number){
			if(ListColRowsSelected.IsNullOrEmpty()) {
				return;
			}
			for(int i=0;i<ListColRowsSelected.Count;i++) {
				if((number < 0 || number > 19) 
					&& _perioSequenceTypeArray[GetSection(ListColRowsSelected[i].Row)][GetSectionRow(ListColRowsSelected[i].Row)]!=PerioSequenceType.GingMargin){//large values are allowed for GingMargin to represent hyperplasia (e.g. 101 to 109 represent -1 to -9)
					MessageBox.Show("Only values 0 through 19 allowed");//just for debugging
					return;
				}
				PerioCell perioCell=GetPerioCell(ListColRowsSelected[i],setText:false);
				//might be able to eliminate these two lines
				perioCell.Text=number.ToString();
				_perioCellArray[ListColRowsSelected[i].Col,ListColRowsSelected[i].Row]=perioCell;
				Invalidate(Rectangle.Ceiling(GetBounds(ListColRowsSelected[i].Col,ListColRowsSelected[i].Row)));
				SetHasChanged(ListColRowsSelected[i].Col,ListColRowsSelected[i].Row);
				PerioSequenceType perioSequenceType=_perioSequenceTypeArray[GetSection(ListColRowsSelected[i].Row)][GetSectionRow(ListColRowsSelected[i].Row)];
				if(perioSequenceType==PerioSequenceType.Probing){ 
					CalculateCAL(ListColRowsSelected[i],alsoInvalidate:true);
					CalculateAttGing(ListColRowsSelected[i],alsoInvalidate:true);
				}
				else if(_perioSequenceTypeArray[GetSection(ListColRowsSelected[i].Row)][GetSectionRow(ListColRowsSelected[i].Row)]==PerioSequenceType.GingMargin){
					ColRow colRow=new ColRow(ListColRowsSelected[i].Col,GetTableRow
						(_idxExamSelected,GetSection(ListColRowsSelected[i].Row),PerioSequenceType.Probing));
					CalculateCAL(colRow,alsoInvalidate:true);
					RefreshGingMarginLabels();//hyperplasia turns the Recession label back into Ging Marg
				}
				else if(perioSequenceType==PerioSequenceType.MGJ){
					ColRow colRow=new ColRow(ListColRowsSelected[i].Col,GetTableRow
						(_idxExamSelected,GetSection(ListColRowsSelected[i].Row),PerioSequenceType.Probing));
					CalculateAttGing(colRow,alsoInvalidate:true);
				}
			}
			AdvanceCell();
		}

		///<summary>Used in LoadData.</summary>
		private void FillDates(){
			int intTableRow;
			for(int examI=0;examI<_idxExamSelected+1;examI++){//-ProbingOffset;examI++){
				for(int sectionI=0;sectionI<4;sectionI++){
					intTableRow=GetTableRow(examI,sectionI,PerioSequenceType.Probing);
					if(intTableRow==-1){
						continue;
					}
					_perioCellArray[0,intTableRow].Text=ListPerioExams[examI].ExamDate.ToShortDateString();
						//=PerioExams.List[examI+ProbingOffset].ExamDate.ToShortDateString();
				}
			}
		}

		///<summary>Fills _rowPosArray and _colPosArray.</summary>
		private void FillPosArrays(){
			_rowPosArray=new float[_perioCellArray.GetLength(1)];
			//int curRow=0;
			int yPos=0;
			//U facial
			for(int i=_perioSequenceTypeArray[0].Length-1;i>=0;i--){
				_rowPosArray[GetTableRow(0,i)]=yPos;
				//MessageBox.Show(GetTableRow(0,i));
				if(_perioSequenceTypeArray[0][i]==PerioSequenceType.Probing){
					yPos+=_heightProb+1;
				}
				else{
					yPos+=_heightShort+1;
				}
			}
			_rowPosArray[GetTableRow(getMaxillary:true)]=yPos;
			yPos+=_heightTooth+1;
			//upper lingual
			for(int i=0;i<_perioSequenceTypeArray[1].Length;i++){
				_rowPosArray[GetTableRow(1,i)]=yPos;
				if(_perioSequenceTypeArray[1][i]==PerioSequenceType.Probing){
					yPos+=_heightProb+1;
				}
				else{
					yPos+=_heightShort+1;
				}
			}
			yPos+=1;//makes a double line between u and L
			//lower lingual
			//MessageBox.Show(GetTableRow(2,3).ToString());
			for(int i=_perioSequenceTypeArray[2].Length-1;i>=0;i--){
				_rowPosArray[GetTableRow(2,i)]=yPos;
				if(_perioSequenceTypeArray[2][i]==PerioSequenceType.Probing){
					yPos+=_heightProb+1;
				}
				else{
					yPos+=_heightShort+1;
				}
			}
			_rowPosArray[GetTableRow(getMaxillary:false)]=yPos;
			yPos+=_heightTooth+1;
			//lower facial
			for(int i=0;i<_perioSequenceTypeArray[3].Length;i++){
				_rowPosArray[GetTableRow(3,i)]=yPos;
				if(_perioSequenceTypeArray[3][i]==PerioSequenceType.Probing){
					yPos+=_heightProb+1;
				}
				else{
					yPos+=_heightShort+1;
				}
			}
			_heightShowing=yPos;
			_colPosArray=new float[49];
			_colPosArray[0]=0;
			int colPos=1+_widthLeft+1;//We loop through the 16 teeth, since they are ints
			for(int i=0;i<16;i++){//looping 0 to 15
				//there are 3 positions per tooth
				//We are filling positions 1 through 49
				_colPosArray[i*3+1]=colPos;
				_colPosArray[i*3+2]=colPos+_widthTooth/3f;
				_colPosArray[i*3+3]=colPos+_widthTooth*2f/3f;
				colPos+=_widthTooth;
			}
			_widthShowing=colPos-1;
		}

		///<summary>Used in LoadData.</summary>
		private ColRow GetCell(int examIndex,PerioSequenceType perioSequenceType,int intTooth,PerioSurf perioSurf){
			int col=0;
			int row=0;
			if(intTooth<=16){
				col=(intTooth*3)-2;//left-most column
				if(perioSurf==PerioSurf.B || perioSurf==PerioSurf.L){
					col++;
				}
				if(intTooth<=8){
					if(perioSurf==PerioSurf.MB || perioSurf==PerioSurf.ML)
						col+=2;
				}
				else{//9-16
					if(perioSurf==PerioSurf.DB || perioSurf==PerioSurf.DL)
						col+=2;
				}
			}
			else{//17-32
				col=((33-intTooth)*3)-2;//left-most column
				if(perioSurf==PerioSurf.B || perioSurf==PerioSurf.L){
					col++;
				}
				if(intTooth>=25){
					if(perioSurf==PerioSurf.MB || perioSurf==PerioSurf.ML)
						col+=2;
				}
				else{//17-24
					if(perioSurf==PerioSurf.DB || perioSurf==PerioSurf.DL)
						col+=2;
				}
			}
			int section;
			if(intTooth<=16){
				if(perioSurf==PerioSurf.MB || perioSurf==PerioSurf.B || perioSurf==PerioSurf.DB){
					section=0;
				}
				else{//Lingual
					section=1;
				}
			}
			else{//17-32
				if(perioSurf==PerioSurf.MB || perioSurf==PerioSurf.B || perioSurf==PerioSurf.DB){
					section=3;
				}
				else{//Lingual
					section=2;
				}
			}
			row=GetTableRow(examIndex,section,perioSequenceType);
			return new ColRow(col,row);
		}

		///<summary>Used in SaveCurExam to retrieve data from grid to save it.</summary>
		private int GetCellBleedValue(int examIndex,int intTooth,PerioSurf perioSurf){
			ColRow colRow=GetCell(examIndex,PerioSequenceType.Probing,intTooth,perioSurf);
			if(colRow.Col==-1 || colRow.Row==-1){
				return 0;
			}
			return (int)_perioCellArray[colRow.Col,colRow.Row].Bleeding;
		}

		///<summary>Gets the current cell as a col,row based on the x-y pixel coordinate supplied.</summary>
		private ColRow GetCellFromPixel(int x,int y){
			int row=0;
			//Values sent by the MouseEventArgs when dragging may sometimes send over a negative number when just outside of the panel, these checks prevent an error from occuring from negative values
			if(y<0){
				y=0;
			}
			if(x<0){
				x=0;
			}
			for(int i=0;i<_rowPosArray.Length;i++){
				if(y<_rowPosArray[i]){
					row=i-1;
					break;
				}
				if(i==_rowPosArray.Length-1){//last row
					row=i;
				}
			}
			int col=0;
			for(int i=0;i<_colPosArray.Length;i++){
				if(x<_colPosArray[i]){
					col=i-1;
					break;
				}
				if(i==_colPosArray.Length-1){//last col
					col=i;
				}
			}
			/*
			if(x<=_widthLeft+1){
				col=0;
			}
			else{
				//1+Wleft+1+(col-1)*(Wmeas+1);
				int toothCol=(x-_widthLeft-1)/_widthTooth-1;//0 through 15. This handles the rounding errors.
				col=(x-_widthLeft-1-(toothCol*_widthTooth))/(_widthTooth/3);
				//col=(int)Math.Floor(((double)(x-_widthLeft-1))/((double)(_widthMeas+1)))+1;
			}*/
			if(col==49){
				col=48;
			}
			return new ColRow(col,row);
		}

		///<summary>Used in SaveCurExam to retrieve data from grid to save it.</summary>
		private int GetCellValue(int examIndex,PerioSequenceType perioSequenceType,int intTooth,PerioSurf perioSurf){
			ColRow colRow=GetCell(examIndex,perioSequenceType,intTooth,perioSurf);
			if(colRow.Col==-1 || colRow.Row==-1){
				return -1;
			}
			//if(intTooth==4)
			//MessageBox.Show(DataArray[curCell.Col,curCell.Row].Text);
			if(_perioCellArray[colRow.Col,colRow.Row].Text==null || _perioCellArray[colRow.Col,colRow.Row].Text==""){
				//MessageBox.Show("empty");
				return -1;
			}
			//MessageBox.Show("full");
			return PIn.Int(_perioCellArray[colRow.Col,colRow.Row].Text);
		}

		///<summary>Returns PerioCell for the colrow passed in. Sets PerioCell in DataArray based on the colrow passed in. Option to not set PerioCell Text.</summary>
		private PerioCell GetPerioCell(ColRow colRow,bool setText) {
			PerioCell perioCell=_perioCellArray[colRow.Col,colRow.Row];
			//Row boundaries come from the section layout. They were fixed numbers (12, 20 and 30) before the auto Att Ging rows were added.
			int rowMaxTeeth=GetTableRow(getMaxillary:true);
			int rowMandTeeth=GetTableRow(getMaxillary:false);
			perioCell.IsFacial=true;
			if(colRow.Row>rowMaxTeeth && colRow.Row<rowMandTeeth) {//maxillary and mandibular lingual sections
				perioCell.IsFacial=false;
			}
			if(colRow.Row<=rowMaxTeeth+_perioSequenceTypeArray[1].Length) {//maxillary sections and the maxillary tooth row
				perioCell.ToothNum=(colRow.Col+2)/3;
			}
			else {
				perioCell.ToothNum=33-(colRow.Col+2)/3;
			}
			if(perioCell.IsFacial) {
				perioCell.ProbingPosition=(colRow.Col-1)%3+1;
			}
			else {
				perioCell.ProbingPosition=3-(colRow.Col-1)%3;
			}
			if(setText) {
				perioCell.Text=GetCellText(colRow.Col,colRow.Row);
			}
			return perioCell;
		}

		/// <summary>Returns a single perio measure from ListPerioMeasures.</summary>
		private PerioMeasure GetPerioMeasure(long examNum,PerioSequenceType perioSequenceType,int toothI){
			return ListPerioMeasures.Find(x=>x.PerioExamNum==examNum && x.SequenceType==perioSequenceType && x.IntTooth==toothI);
		}

		///<summary>Returns -1 if tooth row and not section row.  0 = Maxillary Facial, 1 = Maxillary Lingual, 2 = Mandible Facial, 3 = Mandible Lingual.
		///Used in GetBounds, DrawRow, and OnMouseDown.</summary>
		private int GetSection(int rowIndex){
			if(rowIndex<_perioSequenceTypeArray[0].Length) {//0 = Maxillary Facial
				return 0;
			}
			if(rowIndex==_perioSequenceTypeArray[0].Length){
				return -1;//max teeth
			}
			if(rowIndex<_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length) {//1 = Maxillary Lingual
				return 1;
			}
			if(rowIndex<_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length) {//2 = Mandible Facial
				return 2;
			}
			if(rowIndex==_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length) {//3 = Mandible Lingual
				return -1;//mand teeth
			}
			return 3;
		}

		///<summary>Returns -1 if a tooth row and not a section row.  Used in GetBounds,SetHasChanged, AdvanceCell, and DrawRow</summary>
		private int GetSectionRow(int tableRowIdx){
			if(tableRowIdx<_perioSequenceTypeArray[0].Length){
				return _perioSequenceTypeArray[0].Length-tableRowIdx-1;
			}
			//return 0;
			if(tableRowIdx==_perioSequenceTypeArray[0].Length){
				return -1;//max teeth
			}
			if(tableRowIdx<_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length){
				return tableRowIdx-_perioSequenceTypeArray[0].Length-1;
			}
			if(tableRowIdx<_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length){
				return _perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length-tableRowIdx-1;//-1?
			}
			if(tableRowIdx==_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length){
				return -1;//mand teeth
			}
			return tableRowIdx-_perioSequenceTypeArray[0].Length-1-_perioSequenceTypeArray[1].Length-_perioSequenceTypeArray[2].Length-1;//-1?
		}

		///<summary>Used in GetCell during LoadData. Also used in AdvanceCell when looping to a new section.</summary>
		private int GetTableRow(int examIndex,int section,PerioSequenceType perioSequenceType){
			if(perioSequenceType==PerioSequenceType.Probing || perioSequenceType==PerioSequenceType.BleedSupPlaqCalc){
				if(examIndex-_offsetExam<0){//older exam that won't fit.
					return -1;
				}
				int sectionRow=examIndex-_offsetExam//correct for offset
					+_perioSequenceTypeArray[section].Length-_rowsProbing6;//plus number of non-probing rows
				return GetTableRow(section,sectionRow);
			}
			//for types other than probing and bleeding, do a loop through the non-probing rows:
			for(int i=0;i<_perioSequenceTypeArray[section].Length-_rowsProbing6;i++){
				if(_perioSequenceTypeArray[section][i]==perioSequenceType)
					return GetTableRow(section,i);
			}
			//MessageBox.Show("Error in GetTableRows: seqType not found");
			return -1;
		}

		private int GetTableRow(int section,int sectionRow){
			int retVal=0;
			if(section==0){
				retVal=_perioSequenceTypeArray[0].Length-sectionRow-1;
			}
			else if(section==1){
				retVal=_perioSequenceTypeArray[0].Length+1+sectionRow;
			}
			else if(section==2){
				retVal=_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length-sectionRow-1;
			}
			else
				retVal=_perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length+1+sectionRow;
			return retVal;
		}

		///<summary>If true, then returns the row of the max teeth, otherwise mand.</summary>
		private int GetTableRow(bool getMaxillary){
			if(getMaxillary){
				return _perioSequenceTypeArray[0].Length;
			}
			return _perioSequenceTypeArray[0].Length+1+_perioSequenceTypeArray[1].Length+_perioSequenceTypeArray[2].Length;
		}

		///<summary>Most of the time use GetSection() to calculate the section.  A section corresponds to the maxillary/mandible facial/lingual 
		///(4 sections total, see GetSection() summary)</summary>
		private int GetToothNumCur(int section) {
			return GetToothNumFromColRow(section,ListColRowsSelected[0]);
		}

		private int GetToothNumFromColRow(int section,ColRow colRow) {
			int intTooth=(int)Math.Ceiling((double)colRow.Col/3);
			if(section==2||section==3) {//if on mand
				intTooth=33-intTooth;//wrap
			}
			return intTooth;
		}

		private void InitializeComponent() {
			this.SuspendLayout();
			// 
			// ContrPerio
			// 
			this.ResumeLayout(false);

		}

		///<summary></summary>
		private void KeyArrowDown_Clicked(ColRow colRowSelected) {
			if(!AllowPerioEdit  || ListColRowsSelected.Count!=1) {
				return;
			}
			int colSelected=colRowSelected.Col;
			int rowDownOne=colRowSelected.Row+1;
			int idxMax=_rowPosArray.Length-1;
			for(int i=0;i<idxMax-colRowSelected.Row;i++) {//all of the rows below current row
				int rowNext=rowDownOne+i;
				int sectRowIdx=GetSectionRow(rowNext);
				int section=GetSection(rowNext);
				if(rowNext==-1 ||  rowNext==_rowPosArray.Length) {//Out of bounds.
					SetNewCell(colRowSelected.Col,colRowSelected.Row);
					break;
				}
				if(sectRowIdx==-1 && section==-1) {//Skip "teeth number" rows.  They have no section or sectRowIdx, so they will return as -1
					continue;
				}
				if(PerioMeasures.IsCalculatedSequence(_perioSequenceTypeArray[section][sectRowIdx])){//Skip auto CAL and auto Att Ging rows.
					continue;
				}
				if(_perioSequenceTypeArray[section][sectRowIdx]==PerioSequenceType.Probing){
					if(_idxExamSelected-_offsetExam//correct for offset
						+_perioSequenceTypeArray[section].Length-_rowsProbing6//plus non-probing rows
						!=sectRowIdx)
					{
						continue;
					}
				}
				if(_perioSequenceTypeArray[section][sectRowIdx]==PerioSequenceType.Mobility) {
					int colLeft=colSelected-1;
					int colRight=colSelected+1;
					if(Math.IEEERemainder(((double)colLeft+1),3)==0) {//Currently on the right col of tooth and need to move to the left to get to the middle
						colSelected=colLeft;
					}
					else if(Math.IEEERemainder(((double)colRight+1),3)==0) {//Currently on the left col of tooth and need to move to the right to get to the middle
						colSelected=colRight;
					}
				}
				SetNewCell(colSelected,rowNext);
				break;
			}
			Focus();
		}

		///<summary></summary>
		private void KeyArrowUp_Clicked(ColRow colRowSelected) {
			if(!AllowPerioEdit || ListColRowsSelected.Count!=1) {
				return;
			}
			int colCol=colRowSelected.Col;
			int rowUpOne=colRowSelected.Row-1;
			for(int i=0;i<colRowSelected.Row;i++) {//all the rows above current row
				int rowPrevious=rowUpOne-i;
				int sectRowIdx=GetSectionRow(rowPrevious);
				int section=GetSection(rowPrevious);
				if(rowPrevious==-1 ||  rowPrevious==_rowPosArray.Length) {//Out of bounds.
					SetNewCell(colRowSelected.Col,colRowSelected.Row);
					break;
				}
				if(sectRowIdx==-1 && section==-1) {//Skip "teeth number" rows.  They have no section or sectRowIdx, so they will return as -1
					continue;
				}
				if(PerioMeasures.IsCalculatedSequence(_perioSequenceTypeArray[section][sectRowIdx])){//Skip auto CAL and auto Att Ging rows.
					continue;
				}
				if(_perioSequenceTypeArray[section][sectRowIdx]==PerioSequenceType.Probing){
					if(this._idxExamSelected-_offsetExam//correct for offset
						+_perioSequenceTypeArray[section].Length-_rowsProbing6//plus non-probing rows
						!=sectRowIdx)
					{//not the probing row of current perio exam
						continue;
					}
				}
				if(_perioSequenceTypeArray[section][sectRowIdx]==PerioSequenceType.Mobility) {
					int colLeft=colCol-1;
					int colRight=colCol+1;
					if(Math.IEEERemainder(((double)colLeft+1),3)==0) {//Currently on the right col of tooth and need to go to the left
						colCol=colLeft;
					}
					else if(Math.IEEERemainder(((double)colRight+1),3)==0) {//Currently on the left col of tooth and need to go to the right
						colCol=colRight;
					}
				}
				SetNewCell(colCol,rowPrevious);
				break;
				//MsgBox.Show("CRS.Col="+colCol.ToString()+"\nCRS.Row="+colRowPrevious.ToString());//For debug.
			}
			Focus();
		}

		private void SetHasChanged(int col,int row){
			int section=GetSection(row);
			int sectionRow=GetSectionRow(row);
			int intTooth=(int)Math.Ceiling((double)col/3);//1-16
			if(section==2 || section==3){
				intTooth=33-intTooth;
			}
			//If the section row is outside the array bounds, we simply return.
			if(sectionRow==-1 || sectionRow>=_perioSequenceTypeArray[section].Count() || intTooth>32 || intTooth<1) {
				return;
			}
			PerioSequenceType perioSequenceType=_perioSequenceTypeArray[section][sectionRow];
			if((int)perioSequenceType>Enum.GetNames(typeof(PerioSequenceType)).Length) {
				return;
			}
			ListPerioMeasureItemsChanged.Add(new PerioMeasureItem(perioSequenceType,intTooth));
		}

		private void SetOffsetExam() {
			_offsetExam=0;
			if(!_showPreviousExams || !_showPreviousProbing) {//only the selected exam gets a probing row
				_offsetExam=_idxExamSelected;
				return;
			}
			if(_idxExamSelected>_rowsProbing6-1) {//Example: 8 exams in grid, #7(last one) selected. 7>6-1
				_offsetExam=_idxExamSelected-_rowsProbing6+1;//Example: 7-6+1=2
			}
		}
		#endregion Methods - private

		#region Methods - protected
		/// <summary>Clean up any resources being used.</summary>
		protected override void Dispose( bool disposing )
		{
			if( disposing )
			{
				if(components != null)
				{
					components.Dispose();
				}
				DisposeFitFonts();
			}
			base.Dispose( disposing );
		}

		///<summary></summary>
		protected override bool IsInputKey(Keys keyData) {
			if(keyData==Keys.Left
				|| keyData==Keys.Right
				|| keyData==Keys.Up
				|| keyData==Keys.Down)
				return true;
			return base.IsInputKey(keyData);
		}
		#endregion Methods - protected

		#region Methods - Event Handlers public
		public void KeyPressed(KeyEventArgs e) {
			OnKeyDown(e);
		}
		#endregion Methods - Event Handlers public

		#region Methods - Event Handlers protected
		///<summary></summary>
		protected override void OnKeyDown(KeyEventArgs e)
		{
			if(!AllowPerioEdit) {
				return;
			}
			if(e.Control && !e.Shift && !e.Alt && e.KeyCode==Keys.Z) {
				Undo();
				e.Handled=true;
				e.SuppressKeyPress=true;//the hidden text box of the window would take back its own last letter, which is a number here
				return;
			}
			DoForOperator(() => EnterKeyDown(e),OperatorAct.Move);//SCRIBE-5b
		}

		private void EnterKeyDown(KeyEventArgs e)
		{
			if(ListColRowsSelected.IsNullOrEmpty()) {
				//No cell selected. With teeth selected, the flag keys add the flag to every site of those teeth (26.2).
				if(HasSelectedTeeth() && !e.Control) {
					if(e.KeyCode==Keys.B || e.KeyCode==Keys.Space) {
						ButtonPressedLetter("b");
					}
					else if(e.KeyCode==Keys.S) {
						ButtonPressedLetter("s");
					}
					else if(e.KeyCode==Keys.P) {
						ButtonPressedLetter("p");
					}
					else if(e.KeyCode==Keys.C) {
						ButtonPressedLetter("c");
					}
				}
				return;
			}
			if (_idxExamSelected == -1)
			{
				MessageBox.Show(Lan.g(this, "Please add or select an exam first in the list to the left."));
				return;
			}
			PerioCell perioCell=GetPerioCell(ListColRowsSelected[0],setText:false);
			//MessageBox.Show("key down");
			//e.Handled=true;
			//base.OnKeyDown (e);
			if(e.KeyValue>=96 && e.KeyValue<=105){//keypad 0 through 9
				if(e.Control){
					if(_perioSequenceTypeArray[GetSection(ListColRowsSelected[0].Row)][GetSectionRow(ListColRowsSelected[0].Row)]==PerioSequenceType.GingMargin) {
						int val=(e.KeyValue-96);
						ButtonPressedNumber((val==0?0:val+100));//0 if val==0, val+100 if val != 0
					}
					else { //general case
						ButtonPressedNumber(e.KeyValue-96+10);
					}
				}
				else{
					ButtonPressedNumber(e.KeyValue-96);
				}
			}
			else if(e.KeyValue>=48 && e.KeyValue<=57){//0 through 9
				if(e.Control) {
					if(_perioSequenceTypeArray[GetSection(ListColRowsSelected[0].Row)][GetSectionRow(ListColRowsSelected[0].Row)]==PerioSequenceType.GingMargin) {//gm
						int val=(e.KeyValue-48);
						ButtonPressedNumber((val==0?0:val+100));//0 if val==0, val+100 if val != 0
					}
					else { //general case
						ButtonPressedNumber(e.KeyValue-48+10);
					}
				}
				else{
					ButtonPressedNumber(e.KeyValue-48);
				}
			}
			else if(e.KeyCode==Keys.B){
				ButtonPressedLetter("b");
			}
			else if(e.KeyCode==Keys.Space){
				ButtonPressedLetter("b");
			}
			else if(e.KeyCode==Keys.S){
				ButtonPressedLetter("s");
			}
			else if(e.KeyCode==Keys.P){
				ButtonPressedLetter("p");
			}
			else if(e.KeyCode==Keys.C){
				ButtonPressedLetter("c");
			}
			else if(e.KeyCode==Keys.J){
				ButtonPressedLetter("j");
			}
			else if(e.KeyCode==Keys.G){
				ButtonPressedLetter("g");
			}
			else if(e.KeyCode==Keys.F){
				ButtonPressedLetter("f");
			}
			else if(e.KeyCode==Keys.M){
				ButtonPressedLetter("m");
			}
			else if(e.KeyCode==Keys.OemPeriod){
				ButtonPressedLetter(".");
			}
			else if(e.KeyCode==Keys.Back){
				if(ThreeAtATime){
					for(int i=0;i<3;i++){
							AdvanceCell(isReverse:true);
							ClearValue();
						}
					}
				else{
						AdvanceCell(isReverse:true);
						ClearValue();
					}
				}
			else if(e.KeyCode==Keys.Delete){
				ClearValue();
			}
			else if(e.KeyCode==Keys.Left){//25.4: the arrow keys never change the direction (setDirection:false)
				if(ThreeAtATime){
					for(int i=0;i<3;i++){
						if(EnumAdvanceSequence_==EnumAdvanceSequence.FacialsFirst) {
							AdvanceCell(GetSection(ListColRowsSelected.Last().Row).In(0,2),setDirection:false);
						}
						else if(EnumCurrentDirection_==EnumCurrentDirection.Left) {
							AdvanceCell(isReverse:true,setDirection:false);
						}
						else {
							AdvanceCell(setDirection:false);
						}
					}
				}
				else{
					if(EnumAdvanceSequence_==EnumAdvanceSequence.FacialsFirst) {
						AdvanceCell(GetSection(ListColRowsSelected.Last().Row).In(0,2),setDirection:false);
					}
					else if(EnumCurrentDirection_==EnumCurrentDirection.Right) {
						AdvanceCell(setDirection:false);
					}
					else {
						AdvanceCell(isReverse:true,setDirection:false);
					}
				}
			}
			else if(e.KeyCode==Keys.Right){
				if(ThreeAtATime){
					for(int i=0;i<3;i++){
						if(EnumAdvanceSequence_==EnumAdvanceSequence.FacialsFirst) {
							AdvanceCell(GetSection(ListColRowsSelected.Last().Row).In(1,3),setDirection:false);
						}
						else if(EnumCurrentDirection_==EnumCurrentDirection.Right) {
							AdvanceCell(isReverse:true,setDirection:false);
						}
						else {
							AdvanceCell(setDirection:false);
						}
					}
				}
				else{
					if(EnumAdvanceSequence_==EnumAdvanceSequence.FacialsFirst) {
						AdvanceCell(GetSection(ListColRowsSelected.Last().Row).In(1,3),setDirection:false);
					}
					else if(EnumCurrentDirection_==EnumCurrentDirection.Right) {
						AdvanceCell(isReverse:true,setDirection:false);
					}
					else {
						AdvanceCell(setDirection:false);
					}
				}
			}
			else if(e.KeyCode==Keys.Up) {
				KeyArrowUp_Clicked(ListColRowsSelected.Last());
			}
			else if(e.KeyCode==Keys.Down) {
				KeyArrowDown_Clicked(ListColRowsSelected.Last());
			}
			//else{
			//	return;
			//}
		}

		///<summary></summary>
		protected override void OnMouseDown(MouseEventArgs e){
			if(!AllowPerioEdit) {
				return;
			}
			base.OnMouseDown(e);
			List<ColRow> listColRowsPrev=new List<ColRow>(ListColRowsSelected);
			ListColRowsSelected.Clear();//Each new drag unselects previous drag.
			for(int i=0;i<listColRowsPrev.Count;i++) {
				Invalidate(Rectangle.Ceiling(GetBounds(listColRowsPrev[i].Col,listColRowsPrev[i].Row)));
			}
			_isMouseDown=true;
		}

		protected override void OnMouseMove(MouseEventArgs e) {
			if(!AllowPerioEdit) {
				return;
			}
			base.OnMouseMove(e);
			if(!_isMouseDown) {
				return;
			}
			//Add cells we drag over to ListColRowsSelected. Open Dental 26.2: in any editable data row (the selected exam's probing, Mobility, Furc,
			//Ging Marg, MGJ), not just probing. Every cell of one drag is of the row type where the drag started, so one number goes into one kind
			//of measurement; skipped teeth are passed over, as before.
			ColRow colRowCellMovedOver=GetCellFromPixel(e.X,e.Y);
			if(colRowCellMovedOver.Col==0){
				return;//Left column only for dates
			}
			int section=GetSection(colRowCellMovedOver.Row);
			int sectRowIdx=GetSectionRow(colRowCellMovedOver.Row);
			if(section==-1 || sectRowIdx<0 || sectRowIdx>=_perioSequenceTypeArray[section].Length) {
				//User clicked on a tooth row, not a section row.
				return;
			}
			if(!IsEditableCell(colRowCellMovedOver)) {
				//auto CAL, auto Att Ging and the probing rows of earlier exams take no data. Mobility has one cell per tooth, the middle one, which a
				//drag along the row passes over; the other two are skipped, as a click on them has always been.
				return;
			}
			if(ListColRowsSelected.Count>0 && GetSequenceForColRow(ListColRowsSelected[0])!=GetSequenceForColRow(colRowCellMovedOver)) {
				return;//another kind of row than where the drag started
			}
			if(ListColRowsSelected.Exists(x=>x.Col==colRowCellMovedOver.Col && x.Row==colRowCellMovedOver.Row)
				|| _listSkippedTeeth.Contains(GetPerioCellFromColRow(colRowCellMovedOver).ToothNum))
			{
				return;
			}
			ListColRowsSelected.Add(colRowCellMovedOver);
			Invalidate(Rectangle.Ceiling(GetBounds(colRowCellMovedOver.Col,colRowCellMovedOver.Row)));
			if(HasSelectedTeeth()) {//a cell selection replaces a tooth selection
				selectedTeeth=new ArrayList();
				Invalidate();
			}
		}

		protected override void OnMouseUp(MouseEventArgs e) {
			if(!AllowPerioEdit) {
				return;
			}
			base.OnMouseUp(e);
			SelectOnMouseUp(e);
			RaiseOperatorMoved();//SCRIBE-5b
		}

		private void SelectOnMouseUp(MouseEventArgs e) {
			_isMouseDown=false;
			if(ListColRowsSelected.Count>1) {
				return;//ColRows already selected with drag in OnMouseMove
			}
			ColRow colRowNewCell;
			if(ListColRowsSelected.Count==1) {
				//The mouse moved, but within one cell (or over one editable cell only): a click on that cell, so it gets the direction and focus below.
				colRowNewCell=ListColRowsSelected[0];
			}
			else {
				colRowNewCell=GetCellFromPixel(e.X,e.Y);
			}
			if(colRowNewCell.Col==0){
				return;//Left column only for dates
			}
			int section=GetSection(colRowNewCell.Row);
			if(section==-1){//clicked on a toothNum
				int intTooth=(int)Math.Ceiling((double)colRowNewCell.Col/3);
				if(GetTableRow(false)==colRowNewCell.Row){//if clicked on mand
					intTooth=33-intTooth;
				}
				if(selectedTeeth.Contains(intTooth)){//tooth was already selected
					selectedTeeth.Remove(intTooth);
				}
				else{//tooth was not selected
					selectedTeeth.Add(intTooth);
				}
				Invalidate();//incomplete: just invalidate the area around the tooth num.
				return;
			}
			if(selectedTeeth.Count>0){//if not clicked on a toothnum, but teeth were selected,
				//then deselect all.
				//todo(some day): loop through each individually and only invalidate small area.
				selectedTeeth=new ArrayList();
				Invalidate();
			}
			int sectRowIdx=GetSectionRow(colRowNewCell.Row);
			if(sectRowIdx<0 || sectRowIdx>=_perioSequenceTypeArray[section].Length) {
				//User clicked on a tooth row, not a section row.
				return;
			}
			if(_perioSequenceTypeArray[section][sectRowIdx]==PerioSequenceType.Probing){
				if(_idxExamSelected-_offsetExam//correct for offset
					+_perioSequenceTypeArray[section].Length-_rowsProbing6//plus non-probing rows
					!=sectRowIdx)
				{
					return;//not allowed to click on probing rows other than selectedRow
				}
			}
			else if(_perioSequenceTypeArray[section][sectRowIdx]==PerioSequenceType.Mobility){
				if(Math.IEEERemainder(((double)colRowNewCell.Col+1),3) != 0){//{2,5,8,11};examples of acceptable cols
					return;//for mobility, not allowed to click on anything but B
				}
			}
			else if(PerioMeasures.IsCalculatedSequence(_perioSequenceTypeArray[section][sectRowIdx])){
				return;//never allowed to edit auto CAL or auto Att Ging
			}
			if(section==0 || section==3){
				EnumCurrentDirection_=EnumCurrentDirection.Left;
				DirectionChangedLeft?.Invoke(this,new EventArgs());
			}
			else{//section==1 || section==2
				EnumCurrentDirection_=EnumCurrentDirection.Right;
				DirectionChangedRight?.Invoke(this,new EventArgs());
			}
			SetNewCell(colRowNewCell.Col,colRowNewCell.Row);
			Focus();
		}

		///<summary></summary>
		protected override void OnPaint(PaintEventArgs e){
			//base.OnPaint (e);
			DrawAll(e,UiTheme.GetColorLight(EnumUiColor.ChartBand));
		}

		private void DrawAll(PaintEventArgs e,Color colorBand){
			//Graphics g=e.Graphics;
			DrawBackground(e,colorBand);
			DrawSkippedTeeth(e,colorBand);
			DrawSelectedTeeth(e);
			DrawVoiceMarks(e);//SCRIBE-5b, ContrPerio.Voice.cs
			DrawCurCells(e);
			DrawGridlines(e);
			DrawVoiceMarkFrames(e);
			DrawText(e);
			//DrawTempDots(e);
		}

		///<summary>Draws the chart as it stands in the window, marks and all, on the Graphics of a picture to keep, with the gray bands of the printed
		///chart. DrawToBitmap goes through the screen's device, whose dpi makes the text larger on a scaled screen (SCALED-SCREEN).</summary>
		public void DrawAsShown(Graphics g){
			using PaintEventArgs e=new PaintEventArgs(g,ClientRectangle);
			DrawAll(e,_colorBackShort);
		}

		protected override void OnResize(EventArgs e){
			ComputeSizes();//before base.OnResize, so a Resize handler sees the new factors (FB-2d, 3.1)
			base.OnResize(e);
			Invalidate();
		}

		///<summary>Sets the column widths and row heights from the scale, and with FitToSize grows them to fill the control (FB-2d, 3.1), then
		///fills the position arrays that drawing and the hit test share.</summary>
		private void ComputeSizes(){
			//_widthMeas=LayoutManager.Scale(10);
			_widthTooth=LayoutManager.Scale(33);//3*(10+1)
			_widthLeft=LayoutManager.Scale(72);	//increased from 65 to hold non English-US short dates (dd-mmm-yyyy)
			_heightProb=LayoutManager.Scale(15);
			_heightShort=LayoutManager.Scale(12);
			_heightTooth=LayoutManager.Scale(16);
			_heightMarks=LayoutManager.ScaleF(HEIGHT_MARKS);
			FillPosArrays();
			_rowPosArrayPlain=_rowPosArray;
			_heightShowingPlain=_heightShowing;
			_perioChartFit=PerioChartFit.None;
			int heightProbPlain=_heightProb;
			float heightFactorPlain=1f;
			if(_fitToSize){
				heightFactorPlain=PerioChartFit.Compute(ClientSize.Width,ClientSize.Height,_widthLeft,_widthTooth,_heightShowing+1).HeightFactor;
				int countRowsProbing=_rowsProbing6*_perioSequenceTypeArray.Length;
				int heightMore=Math.Min(LayoutManager.Scale(HEIGHT_MARKS_MORE),(ClientSize.Height-1-_heightShowing)/countRowsProbing);
				if(heightMore>0){
					_heightProb+=heightMore;
					_heightMarks+=heightMore;
					FillPosArrays();
				}
				_perioChartFit=PerioChartFit.Compute(ClientSize.Width,ClientSize.Height,_widthLeft,_widthTooth,_heightShowing+1);
			}
			if(_perioChartFit.IsGrown){
				float heightFactor=_perioChartFit.HeightFactor;
				_widthLeft=PerioChartFit.GrowLength(_widthLeft,heightFactor);
				_heightProb=PerioChartFit.GrowLength(_heightProb,heightFactor);
				_heightMarks*=heightFactor;
				_heightShort=PerioChartFit.GrowLength(_heightShort,heightFactor);
				_heightTooth=PerioChartFit.GrowLength(_heightTooth,heightFactor);
				_widthTooth=PerioChartFit.GrowToothWidth(_widthTooth,_perioChartFit.WidthFactor);
				FillPosArrays();
			}
			_pixelsNumber=Math.Min(PerioChartFit.NumberPixels(heightProbPlain)*heightFactorPlain,(_heightProb-_heightMarks)*1.35f);//a digit is about 0.72 of its font's size
			UpdateFitFonts();
		}

		///<summary>PERIO-MARKS: where a height of the chart without added room (factor 1) is now. The probing rows can have grown more than the others.</summary>
		public float GetYNow(float yPlain){
			float[] arrayPlain=_rowPosArrayPlain.Append(_heightShowingPlain).ToArray();
			float[] arrayNow=_rowPosArray.Append(_heightShowing).ToArray();
			Array.Sort(arrayPlain,arrayNow);
			int idx=Array.FindLastIndex(arrayPlain,arrayPlain.Length-2,x => x<=yPlain);
			if(idx<0){
				return yPlain;
			}
			return arrayNow[idx]+(yPlain-arrayPlain[idx])*(arrayNow[idx+1]-arrayNow[idx])/(arrayPlain[idx+1]-arrayPlain[idx]);
		}

		///<summary>FB-2d (3.1): the grown label font and the typed numbers' font, or none at factor 1.</summary>
		private void UpdateFitFonts(){
			DisposeFitFonts();
			if(!_perioChartFit.IsGrown){
				return;
			}
			_fontFit=new Font(Font.FontFamily,Font.Size*_perioChartFit.HeightFactor,Font.Style,Font.Unit);
			_fontNumberFit=new Font(Font.FontFamily,_pixelsNumber,FontStyle.Regular,GraphicsUnit.Pixel);
		}

		private void DisposeFitFonts(){
			_fontFit?.Dispose();
			_fontFit=null;
			_fontNumberFit?.Dispose();
			_fontNumberFit=null;
		}

		protected override void OnFontChanged(EventArgs e){
			base.OnFontChanged(e);
			UpdateFitFonts();
		}
		#endregion Methods - Event Handlers protected

		#region Methods - Event Handlers private
		private void DrawBackground(System.Windows.Forms.PaintEventArgs e,Color colorBand){
			Graphics g=e.Graphics;
			using SolidBrush brushBand=new SolidBrush(colorBand);
			int top;
			int bottom;
			g.FillRectangle(SystemBrushes.Control,ClientRectangle);
			g.FillRectangle(Brushes.White,0,0,_widthShowing,_heightShowing);
			int yPos1=1+_rowsProbing6*(_heightProb+1);
			int yPos2=yPos1+(_perioSequenceTypeArray[0].Length-_rowsProbing6)*(_heightShort+1)-1;
			top=yPos1;
			bottom=yPos2;
			g.FillRectangle(brushBand,0,top,_widthShowing,bottom-top);
			yPos1=yPos2+1+_heightTooth+1;
			yPos2=yPos1+(_perioSequenceTypeArray[1].Length-_rowsProbing6)*(_heightShort+1)-1;
			top=yPos1;
			bottom=yPos2;
			g.FillRectangle(brushBand,0,top,_widthShowing,bottom-top);
			yPos1=yPos2+1+_rowsProbing6*(_heightProb+1)+1+_rowsProbing6*(_heightProb+1);
			yPos2=yPos1+(_perioSequenceTypeArray[2].Length-_rowsProbing6)*(_heightShort+1)-1;
			top=yPos1;
			bottom=yPos2;
			g.FillRectangle(brushBand,0,top,_widthShowing,bottom-top);
			yPos1=yPos2+1+_heightTooth+1;
			yPos2=yPos1+(_perioSequenceTypeArray[3].Length-_rowsProbing6)*(_heightShort+1)-1;
			top=yPos1;
			bottom=yPos2;
			g.FillRectangle(brushBand,0,top,_widthShowing,bottom-top);
		}

		///<summary>Draws the highlighted background for the current cells.</summary>
		private void DrawCurCells(System.Windows.Forms.PaintEventArgs e){
			if(ListColRowsSelected.IsNullOrEmpty()){
				return;
			}
			if(!AllowPerioEdit) {
				return;
			}
			Graphics g=e.Graphics;
			for(int i=0;i<ListColRowsSelected.Count;i++) {
				RectangleF rectangleFBounds=GetBounds(ListColRowsSelected[i].Col,ListColRowsSelected[i].Row);
				if(_perioSequenceTypeArray[GetSection(ListColRowsSelected[i].Row)][GetSectionRow(ListColRowsSelected[i].Row)]==PerioSequenceType.Probing){
					rectangleFBounds=new RectangleF(rectangleFBounds.X,rectangleFBounds.Y+_heightProb-_heightShort,
						rectangleFBounds.Width,_heightShort);
				}
				int top=(int)rectangleFBounds.Top;
				int bottom=(int)rectangleFBounds.Bottom;
				int left=(int)rectangleFBounds.Left;
				int right=(int)rectangleFBounds.Right;
				if(e.ClipRectangle.Bottom>=rectangleFBounds.Top && e.ClipRectangle.Top<=rectangleFBounds.Bottom
					&& e.ClipRectangle.Right>=rectangleFBounds.Left && e.ClipRectangle.Left<=rectangleFBounds.Right)
				{//if the clipping rect includes any part of the CurCell
					if(e.ClipRectangle.Bottom<=bottom){
						bottom=e.ClipRectangle.Bottom;
					}
					if(e.ClipRectangle.Top>=top){
						top=e.ClipRectangle.Top;
					}
					if(e.ClipRectangle.Right<=right){
						right=e.ClipRectangle.Right;
					}
					if(e.ClipRectangle.Left>=left){
						left=e.ClipRectangle.Left;
					}
					g.FillRectangle(new SolidBrush(_colorHighlight),left,top
						,right-left,bottom-top);
				}
			}
		}

		private void DrawGridlines(System.Windows.Forms.PaintEventArgs e){
			Graphics g=e.Graphics;
			Pen penMain=new Pen(_colorLinesMain);
			Pen penMinor=new Pen(_colorLinesMinor);
			//Lines are generally drawn across top or left of each row or column
			//horizontal minor. Black will draw on top of them where needed.
			for(int i=0;i<_rowPosArray.Length;i++){
				g.DrawLine(penMinor,0,(int)_rowPosArray[i],_widthShowing,(int)_rowPosArray[i]);
			}
			//vertical
			g.DrawLine(penMain,0,0,0,_heightShowing);
			for(int i=1;i<_colPosArray.Length;i+=3){
				if(i==1 || i==25){
					g.DrawLine(penMain,_colPosArray[i],0,_colPosArray[i],_heightShowing);
				}
				else{
					g.DrawLine(penMinor,_colPosArray[i],0,_colPosArray[i],_heightShowing);
				}
			}
			g.DrawLine(penMain,_widthShowing,0,_widthShowing,_heightShowing);
			//Horizontal Main
			g.DrawLine(penMain,0,0,_widthShowing,0);
			int y=(int)_rowPosArray[GetTableRow(0,0,PerioSequenceType.MGJ)];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			y=(int)_rowPosArray[GetTableRow(0,0,PerioSequenceType.Mobility)+1];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			y=(int)_rowPosArray[GetTableRow(0,1,PerioSequenceType.Furcation)];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			y=(int)_rowPosArray[GetTableRow(0,1,PerioSequenceType.GingMargin)+1];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			y=(int)_rowPosArray[GetTableRow(1,_perioSequenceTypeArray[1].Length)];
			using(Pen penHeavy=new Pen(Color.Black,2f)){
				g.DrawLine(penHeavy,0,y,_widthShowing,y);
			}
			y=(int)_rowPosArray[GetTableRow(0,2,PerioSequenceType.MGJ)];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			y=(int)_rowPosArray[GetTableRow(0,2,PerioSequenceType.Furcation)+1];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			y=(int)_rowPosArray[GetTableRow(0,3,PerioSequenceType.Mobility)];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			y=(int)_rowPosArray[GetTableRow(0,3,PerioSequenceType.MGJ)+1];
			g.DrawLine(penMain,0,y,_widthShowing,y);
			g.DrawLine(penMain,0,_heightShowing,_widthShowing,_heightShowing);
			penMain.Dispose();
			penMinor.Dispose();
		}

		private void DrawRow(int rowIndex,PaintEventArgs e){
			Graphics g=e.Graphics;
			e.Graphics.SmoothingMode=SmoothingMode.HighQuality;//.AntiAlias;
			//e.Graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
			//e.Graphics.TextRenderingHint=TextRenderingHint.AntiAlias;
			Font font;
			Color colorText;
			StringFormat stringFormat=new StringFormat();
			RectangleF rectangleF;
			bool drawOld;
			int redThresh=0;
			int cellValue=0;
			for(int i=0;i<_perioCellArray.GetLength(0);i++){//loop through all columns in the row
				rectangleF=GetBounds(i,rowIndex);
				font=(Font)(_fontFit??Font).Clone();//FB-2d (3.1): grown with the chart
				//font=new Font("Arial",8,FontStyle.Regular);
				colorText=Color.Black;
				//test for clip later
				if(i==0){//first column, dates and row labels
					float x=rectangleF.Right-g.MeasureString(_perioCellArray[i,rowIndex].Text,font).Width-1;
					float y=rectangleF.Top-1;
					if(GetSection(rowIndex)!=-1 && _perioSequenceTypeArray[GetSection(rowIndex)][GetSectionRow(rowIndex)]==PerioSequenceType.Probing){//date
						y+=LayoutManager.ScaleF(3)*_perioChartFit.HeightFactor;
					}
					e.Graphics.DrawString(_perioCellArray[i,rowIndex].Text,font,new SolidBrush(colorText),x,y);
					continue;
				}
				else if(GetSection(rowIndex)==-1){//tooth row
					//Debug.WriteLine("row:"+row+" col:"+i);
					font=new Font(_fontFit??Font,FontStyle.Bold);
					stringFormat.Alignment=StringAlignment.Center;
					rectangleF=new RectangleF(rectangleF.X,rectangleF.Y+2,rectangleF.Width,rectangleF.Height);
					e.Graphics.DrawString(_perioCellArray[i,rowIndex].Text,font,
						new SolidBrush(colorText),rectangleF,stringFormat);
					//e.Graphics.DrawString(DataArray[i,row].Text,Font,Brushes.Black,rect);
					continue;
				}
				stringFormat.Alignment=StringAlignment.Center;//center left/right
				if(_perioSequenceTypeArray[GetSection(rowIndex)][GetSectionRow(rowIndex)]==PerioSequenceType.Probing){
					//The first pixel each way is the grid's line, and in a grown chart the first two: the line in the middle is wider. A little stays free between the marks and the number.
					int widthLine=_perioChartFit.IsGrown ? 2 : 1;
					PerioMarks.Draw(e.Graphics,new RectangleF(rectangleF.X+widthLine,rectangleF.Y+1,rectangleF.Width-(widthLine==2 ? 2 : 0),_heightMarks-(_perioChartFit.IsGrown ? 2f : 1.5f)),_perioCellArray[i,rowIndex].Bleeding,
						new PerioMarkColors(_colorPlaque,_colorCalc,_colorBlood,_colorSuppuration));
					//The font brings a little room of its own above the digit, more where the number is not centred in what is left.
					float heightAbove=_heightMarks-LayoutManager.ScaleF(_perioChartFit.IsGrown ? .8f*_perioChartFit.HeightFactor : 2f);
					rectangleF=new RectangleF(rectangleF.X,rectangleF.Y+heightAbove,rectangleF.Width,rectangleF.Height-heightAbove);
				}
				if((_perioCellArray[i,rowIndex].Text==null || _perioCellArray[i,rowIndex].Text=="")
						&& (_perioCellArray[i,rowIndex].OldText==null || _perioCellArray[i,rowIndex].OldText=="")){
					continue;//no text to draw
				}
				if(_perioCellArray[i,rowIndex].Text==null || _perioCellArray[i,rowIndex].Text==""){//No data recorded by user for the current cell. Display the old text from the previous perio exam.
					drawOld=true;
					cellValue=PIn.Int(_perioCellArray[i,rowIndex].OldText);
					if(cellValue>100) {//used for negative numbers
						cellValue=100-cellValue;//i.e. 100-103 = -3
					}
					colorText=Color.Gray;
				}
				else{
					drawOld=false;
					cellValue=PIn.Int(_perioCellArray[i,rowIndex].Text);
					if(cellValue>100) {//used for negative numbers
						cellValue=100-cellValue;//i.e. 100-103 = -3
					}
					colorText=Color.Black;
					if(!AllowPerioEdit) {
						colorText=Color.Gray;
					}
				}
				//test for red
				switch(_perioSequenceTypeArray[GetSection(rowIndex)][GetSectionRow(rowIndex)]){
					case PerioSequenceType.Probing:
						redThresh=PrefC.GetInt(PrefName.PerioRedProb);
						break;
					case PerioSequenceType.MGJ:
						redThresh=PrefC.GetInt(PrefName.PerioRedMGJ);
						break;
					case PerioSequenceType.GingMargin:
						redThresh=PrefC.GetInt(PrefName.PerioRedGing);
						break;
					case PerioSequenceType.CAL:
						redThresh=PrefC.GetInt(PrefName.PerioRedCAL);
						break;
					case PerioSequenceType.Furcation:
						redThresh=PrefC.GetInt(PrefName.PerioRedFurc);
						break;
					case PerioSequenceType.Mobility:
						redThresh=PrefC.GetInt(PrefName.PerioRedMob);
						break;
					case PerioSequenceType.AttGing:
						//ODOPTS: PerioRedAttGing, red at or below the threshold like MGJ; without a threshold never red, as in 24.4
						redThresh=PerioMeasures.GetRedAttGing()??int.MinValue;
						break;
				}
				bool isRedAtOrBelow=_perioSequenceTypeArray[GetSection(rowIndex)][GetSectionRow(rowIndex)].In(PerioSequenceType.MGJ,PerioSequenceType.AttGing);
				if((isRedAtOrBelow && cellValue<=redThresh)
					||(!isRedAtOrBelow && cellValue>=redThresh))
				{
					if(drawOld) {
						colorText=_colorOldTextRed;
					}
					else {
						colorText=_colorRedText;
						if(!AllowPerioEdit) {
							colorText=_colorOldTextRed;
						}
					}
					font=new Font(_fontNumberFit??Font,FontStyle.Bold);
				}
				if(_perioChartFit.IsGrown){//FB-2d (3.1): the number in the grown font, centred in the part of the cell below the dots
					DrawNumberFit(e.Graphics,cellValue,_perioSequenceTypeArray[GetSection(rowIndex)][GetSectionRow(rowIndex)],font,colorText,rectangleF);
					continue;
				}
				//if number is two digits:
				if(cellValue>9){
					font=new Font("SmallFont",LayoutManager.ScaleF(7));
					rectangleF=new RectangleF(rectangleF.X-2,rectangleF.Y+1,rectangleF.Width+5,rectangleF.Height);
				}
				//if number is negative. "+" symbol is wider than "1" symbol so hand it seperately here.
				if(cellValue<0) {
					font=new Font("SmallFont",LayoutManager.ScaleF(7));
					rectangleF=new RectangleF(rectangleF.X-3,rectangleF.Y+1,rectangleF.Width+5,rectangleF.Height);//shift text left, 1 more pixel than usual.
				}
				//e.Graphics.DrawString(cellValue.ToString(),Font,Brushes.Black,rect);
				if((_perioSequenceTypeArray[GetSection(rowIndex)][GetSectionRow(rowIndex)]==PerioSequenceType.GingMargin)) {
					e.Graphics.DrawString(cellValue.ToString().Replace('-','+'),font,new SolidBrush(colorText),rectangleF.X,rectangleF.Y);//replace '-' with '+' for Gingival Margin Hyperplasia
				}
				else {
					e.Graphics.DrawString(cellValue.ToString(),font,new SolidBrush(colorText),rectangleF.X,rectangleF.Y);
				}
			}//i col
		}

		///<summary>FB-2d (3.1): draws a typed number in a grown chart, in the numbers' font (bold when it is red), centred in its cell and made
		///smaller only when it would not fit the cell's width (two digits, a sign).</summary>
		private void DrawNumberFit(Graphics g,int cellValue,PerioSequenceType perioSequenceType,Font fontCell,Color colorText,RectangleF rectangleF){
			string text=cellValue.ToString();
			if(perioSequenceType==PerioSequenceType.GingMargin){
				text=text.Replace('-','+');//gingival margin hyperplasia
			}
			FontStyle fontStyle=fontCell.Bold ? FontStyle.Bold : FontStyle.Regular;
			float sizePixels=_fontNumberFit.Size;
			using StringFormat stringFormat=new StringFormat(StringFormat.GenericTypographic);
			stringFormat.Alignment=StringAlignment.Center;
			stringFormat.LineAlignment=StringAlignment.Center;
			stringFormat.FormatFlags|=StringFormatFlags.NoWrap|StringFormatFlags.NoClip;
			using Font fontMeasure=new Font(_fontNumberFit.FontFamily,sizePixels,fontStyle,GraphicsUnit.Pixel);
			float widthText=g.MeasureString(text,fontMeasure,PointF.Empty,stringFormat).Width;
			if(widthText>rectangleF.Width-1 && widthText>0){
				sizePixels=Math.Max(1f,sizePixels*(rectangleF.Width-1)/widthText);
			}
			using Font font=new Font(_fontNumberFit.FontFamily,sizePixels,fontStyle,GraphicsUnit.Pixel);
			using SolidBrush brush=new SolidBrush(colorText);
			g.DrawString(text,font,brush,rectangleF,stringFormat);
		}
		///<summary>Draws the highlighted background for selected teeth(not used very often unless user has been clicking on tooth numbers in preparation for setting skipped teeth. Then, highlighting goes away.</summary>
		private void DrawSelectedTeeth(System.Windows.Forms.PaintEventArgs e){
			if(selectedTeeth==null || selectedTeeth.Count==0)
				return;
			Graphics g=e.Graphics;
			float xLoc=0;
			float yLoc=0;
			float height=0;
			float width=0;
			RectangleF rectangleFBounds;//used in the loop to represent the bounds to be greyed
			for(int i=0;i<selectedTeeth.Count;i++){
				if((int)selectedTeeth[i]<17){//max tooth
					xLoc=1+_widthLeft+1+((int)selectedTeeth[i]-1)*_widthTooth;
					yLoc=_rowPosArray[GetTableRow(getMaxillary:true)];
					height=_heightTooth;
					width=_widthTooth;
				}
				else{//mand tooth
					xLoc=1+_widthLeft+1+(33-(int)selectedTeeth[i]-1)*_widthTooth;
					yLoc=_rowPosArray[GetTableRow(getMaxillary:false)];
					height=_heightTooth;
					width=_widthTooth;
				}
				rectangleFBounds=new RectangleF(xLoc,yLoc,width,height);
				int top=(int)rectangleFBounds.Top;
				int bottom=(int)rectangleFBounds.Bottom;
				int left=(int)rectangleFBounds.Left;
				int right=(int)rectangleFBounds.Right;
				//test clipping rect later
				g.FillRectangle(new SolidBrush(_colorHighlight),left,top
					,right-left,bottom-top);
			}
		}

		///<summary>Draws the background of the skipped teeth, in the bands' color.</summary>
		private void DrawSkippedTeeth(System.Windows.Forms.PaintEventArgs e,Color colorBand){
			using SolidBrush brushBand=new SolidBrush(colorBand);
			if(_listSkippedTeeth==null || _listSkippedTeeth.Count==0)
				return;
			Graphics g=e.Graphics;
			float xLoc=0;
			float yLoc=0;
			float height=0;
			float width=0;
			RectangleF retangleFBounds;//used in the loop to represent the bounds of the entire tooth to be greyed
			for(int i=0;i<_listSkippedTeeth.Count;i++){
				if((int)_listSkippedTeeth[i]<17){//max tooth
					xLoc=1+_widthLeft+1+((int)_listSkippedTeeth[i]-1)*_widthTooth;
					//xLoc=1+Wleft+1+(col-1)*(Wmeas+1);
					yLoc=1;
					height=_rowPosArray[GetTableRow(1,_perioSequenceTypeArray[1].Length-1)]-yLoc+_heightProb;
					width=_widthTooth;
				}
				else{//mand tooth
					xLoc=1+_widthLeft+1+(33-(int)_listSkippedTeeth[i]-1)*_widthTooth;
					yLoc=_rowPosArray[GetTableRow(2,_perioSequenceTypeArray[2].Length-1)];
					height=_rowPosArray[GetTableRow(3,_perioSequenceTypeArray[3].Length-1)]-yLoc+_heightProb;
					width=_widthTooth;
				}
				retangleFBounds=new RectangleF(xLoc,yLoc,width,height);
				int top=(int)retangleFBounds.Top;
				int bottom=(int)retangleFBounds.Bottom;
				int left=(int)retangleFBounds.Left;
				int right=(int)retangleFBounds.Right;
				//test clipping rect later
				//MessageBox.Show(bounds.ToString());
				g.FillRectangle(brushBand,left,top
					,right-left,bottom-top);
			}
		}

		//private void DrawTempDots(System.Windows.Forms.PaintEventArgs e){
			//Graphics g=e.Graphics;
			//for(int i=0;i<TopCoordinates.Length;i++){
			//	g.DrawLine(Pens.Red,20,TopCoordinates[24],25,TopCoordinates[24]);
			//}
		//}

		private void DrawText(System.Windows.Forms.PaintEventArgs e){
			//Graphics g=e.Graphics;
			//int dataL=DataArray.GetLength(1);
			for(int i=0;i<_perioCellArray.GetLength(1);i++){//loop through all rows in the table
				DrawRow(i,e);
			}
		}
		#endregion Methods - Event Handlers private

		#region Methods - Perio Advance
		///<summary>Returns the starting ColRow(position) for the passed in tooth.</summary>
		public ColRow GetAutoAdvanceColRow(int intTooth,bool isFacial,PerioSequenceType perioSequenceType,bool isReverse) {
			int x=-1;
			int y=-1;
			if(isFacial) {
				if(intTooth.Between(1,16)) {
					x=(intTooth)*3-(isReverse ? 0 : 2);//left most column. if isReverse, than right most column.
					if(perioSequenceType==PerioSequenceType.Mobility) {
						x+=(isReverse ? -1 : 1);//Middle column
					}
				}
				else {//Tooth 17-32
					x=(32-intTooth)*3+ (isReverse ? 1 : 3);//Right most column. if isReverse, get left most column
					if(perioSequenceType==PerioSequenceType.Mobility) {
						x+=(isReverse ? 1 : -1);//middle column
					}
				}
			}
			else {//Lingual
				if(intTooth.Between(1,16)) {
					x=(intTooth)*3 + (isReverse ? -2 : 0);//Right most column. If isReverse, get left most column.
				}
				else {//Tooth 17-32
					x=(32-intTooth)*3 + (isReverse ? 3 : 1);//Left most column. If isReverse, get right most column.
				}
			}
			y=GetTableRow(IdxExamSelected,GetSection(intTooth,isFacial),perioSequenceType);
			return new ColRow(x,y);
		}

		///<summary>Gets the bounds for a single cell.</summary>
		private RectangleF GetBounds(int col,int row){
			float xLoc=_colPosArray[col];

			/*if(col==0){
				xLoc=0;
			}
			else{
				xLoc=1+_widthLeft+1+(col-1)*(_widthTooth/3f);
				//xLoc=1+_widthLeft+1+(col-1)*(_widthMeas+1);
			}*/
			if(GetSection(row)==-1){//tooth row
				xLoc-=_widthTooth/3f-1;
				//xLoc-=_widthMeas;
			}
			float h=0;
			//if(row==24){
			//	MessageBox.Show(RowTypes[GetSection(row)][GetSectionRow(row)].ToString());
				//MessageBox.Show(GetSection(row).ToString()+","+GetSectionRow(row).ToString());
			//}
			//try{
			if(GetSection(row)==-1){//tooth row
				h=_heightTooth;
			}
			else if(_perioSequenceTypeArray[GetSection(row)][GetSectionRow(row)]==PerioSequenceType.Probing){//probing
				h=_heightProb;
			}
			else{
				h=_heightShort+1;//added the 1 so that a lower case y can drop a little lower.
			}
			//}
			//catch{
			//	MessageBox.Show(row.ToString());
			//}
			float w;
			if(GetSection(row)==-1){//tooth row
				w=_widthTooth-3;
				//w=_widthMeas*3;
			}
			else if(col==0){
				w=_widthLeft+1;
			}
			else{
				w=_widthTooth/3f-1;
				//w=_widthMeas;
			}
			//try{
			//if(row==10)
			//	MessageBox.Show(TopCoordinates[row].ToString());
			return new RectangleF(xLoc,_rowPosArray[row],w,h);
			//}
			//catch{
				//MessageBox.Show(row.ToString());
			//}
			//return new RectangleF(0,0,70,20);
		}

		///<summary>Returns either the next or previous AutoAdvancePositions from the list. Considers skipped teeth. Recursive method.</summary>
		public PerioAdvancePos GetPerioAdvancePosFromList(PerioAdvancePos perioAdvancePos,bool getNext,PerioSequenceType perioSequenceType,List<PerioAdvancePos> listPerioAdvancePoss)
		{
			PerioAdvancePos perioAdvancePosMove=GetPrevious(perioAdvancePos,listPerioAdvancePoss);
			if(getNext){
				perioAdvancePosMove=GetNext(perioAdvancePos,listPerioAdvancePoss); 
			}
			if(perioAdvancePosMove==null) {
				return null;//Most likely the last one
			}
			bool isMaxillaryMGJ = perioSequenceType==PerioSequenceType.MGJ && perioAdvancePosMove.ToothNum.Between(1,16);
			bool isMaxillaryMGJOrMobility = isMaxillaryMGJ || perioSequenceType==PerioSequenceType.Mobility;
			if(isMaxillaryMGJOrMobility && !perioAdvancePosMove.IsFacial) {
				//The perio chart does not have MGJ for Lingual teeth 1-16. Find the next available AutoAdvancePosition from list.
				PerioAdvancePos perioAdvancePosMGJ=perioAdvancePosMove;
				return GetPerioAdvancePosFromList(perioAdvancePosMGJ,getNext,perioSequenceType,listPerioAdvancePoss);
			}
			//Check to make sure the perioPath is not marked as skipped.
			if(perioAdvancePosMove!=null && _listSkippedTeeth.Contains(perioAdvancePosMove.ToothNum)) {
				return GetPerioAdvancePosFromList(perioAdvancePosMove,getNext,perioSequenceType,listPerioAdvancePoss);
			}
			return perioAdvancePosMove;
		}

		public static PerioAdvancePos GetNext(PerioAdvancePos perioAdvancePos,List<PerioAdvancePos> listPerioAdvancePoss) {
			try {
				return listPerioAdvancePoss.SkipWhile(x => !x.Equals(perioAdvancePos)).Skip(1).First();
			}
			catch {
				return null;
			}
		}

		public static PerioAdvancePos GetPrevious(PerioAdvancePos perioAdvancePos,List<PerioAdvancePos> listPerioAdvancePoss) {
			try {
				return listPerioAdvancePoss.TakeWhile(x => !x.Equals(perioAdvancePos)).Last();
			}
			catch {
				return null;
			}
		}

		///<summary>Finds the next cell based on where the cursor currently is. Returns null if there is no next cell.</summary>
		public ColRow TryFindNextCell(ColRow colRow,bool isReverse,bool setDirection=true) {
			ColRow colRowNext=colRow;
			PerioSequenceType perioSequenceType=_perioSequenceTypeArray[GetSection(colRowNext.Row)][GetSectionRow(colRowNext.Row)];
			bool startedOnSkipped=false;//special situation:
			int section=GetSection(colRowNext.Row);//used to test skipped teeth
			int newSection=section;//in case it doesn't change
			int intTooth=GetToothNumCur(section);//used to test skipped teeth
			if(_listSkippedTeeth.Contains(intTooth)){
				startedOnSkipped=true;
			}
			int limit=0;
			int count=0;//count the number of positions skipped.
			while(true){
				if(limit>400){//the 400 limit is just a last resort. Should always break manually.
					break;
				}
				limit++;
				section=GetSection(colRowNext.Row);
				if(EnumAdvanceSequence_==EnumAdvanceSequence.FacialsFirst) {//Facials First path
					colRowNext=TryAutoAdvanceFacialsFirst(colRow,startedOnSkipped,isReverse,setDirection);
					if(colRowNext==null){
						return null;
					}
					return colRowNext;
				}
				//to the right
				if((EnumCurrentDirection_==EnumCurrentDirection.Left && isReverse) || (EnumCurrentDirection_==EnumCurrentDirection.Right && !isReverse)) {
					colRowNext=TryAutoAdvanceRight(colRowNext,section,setDirection,perioSequenceType,startedOnSkipped,count);
					if(colRowNext==null) {
						return null;
					}
					if(_shouldJumpBack){
						count++;//this could be big number
					}
				}
				//to the left
				else{//((DirectionIsRight && isBackspace) || !DirectionIsRight){
					colRowNext=TryAutoAdvanceLeft(colRowNext,section,setDirection,perioSequenceType);
					if(colRowNext==null) {
						return null;
					}
				}
				intTooth=GetToothNumFromColRow(GetSection(colRowNext.Row),colRowNext);//next tooth
				bool isValidLoc=true;//used when testing for skipped tooth and mobility location
				//We still want to move between skipped teeth, so only mark the next location as invalid if starting on an unskipped tooth and going to a skipped tooth.
				if(_listSkippedTeeth.Contains(intTooth) && !startedOnSkipped) {
					isValidLoc=false;
				}
				if(_perioSequenceTypeArray[GetSection(colRowNext.Row)][GetSectionRow(colRowNext.Row)]==PerioSequenceType.Mobility) {
					if(Math.IEEERemainder(((double)colRowNext.Col+1),3) != 0) {//{2,5,8,11};examples of acceptable cols
						isValidLoc=false;//for mobility, not allowed to click on anything but B
					}
				}
				else if(startedOnSkipped) {//since we started on a skipped tooth
					return colRowNext;//we can continue entry on a skipped tooth.
				}
				if(isValidLoc) {
					return colRowNext;
				}
				//otherwise, continue to loop in search of a valid loc
			}//while
			return null;
		}

		public bool IsCellTextEmpty(ColRow colRow) {
			return string.IsNullOrEmpty(GetCellText(colRow.Col,colRow.Row));
		}

		///<summary>Moves the current colrow to the next position. Returns null if it can't advance.</summary>
		private ColRow TryAutoAdvanceFacialsFirst(ColRow colRowSelected,bool startedOnSkipped,bool isReverse,bool setDirection) {
			PerioCell perioCellSelected=GetPerioCellFromColRow(colRowSelected);
			ColRow colRowNext=colRowSelected;
			PerioSequenceType perioSequenceType=GetSequenceForColRow(colRowNext);
			int section=GetSection(colRowNext.Row);//used to test skipped teeth
			List<PerioAdvancePos> listPerioAdvancePoss=PerioAdvancePos.GetPath(EnumAdvanceSequence.FacialsFirst);
			bool isFacial=perioCellSelected.IsFacial;
			PerioAdvancePos perioAdvancePos=listPerioAdvancePoss.FirstOrDefault(x => x.ToothNum==perioCellSelected.ToothNum && x.IsFacial==isFacial);
			if(perioAdvancePos==null) {
				//We some how could not find the next colrow. Return the initial colrow.
				return colRowNext;
			}
			//listAutoAdvancePositions should be in the order the preference specified(sequential order) so the next and previous positions will be the actual next and previous paths.
			PerioAdvancePos perioAdvancePosNext=GetPerioAdvancePosFromList(perioAdvancePos,getNext:true,perioSequenceType,listPerioAdvancePoss);
			//25.4: a direction chosen with the Current Direction buttons holds in its section, for entry and Backspace (not for the arrow keys, which
			//pass setDirection false). isAgainstPath replaces isReverse below: entry in the chosen reverse direction also moves against the path.
			bool isDirectionManual=setDirection && IsDirectionManual(section);
			EnumCurrentDirection enumCurrentDirectionForward=PerioDirectionRules.GetForwardDirection(perioAdvancePos.EnumCurrentDirection2,
				EnumCurrentDirection_,isDirectionManual);
			bool isAgainstPath=PerioDirectionRules.IsAgainstPath(perioAdvancePos.EnumCurrentDirection2,enumCurrentDirectionForward,isReverse);
			bool shouldAdvanceLeft=false;
			if(perioAdvancePos.EnumCurrentDirection2==EnumCurrentDirection.Left){
				shouldAdvanceLeft=true;
			}
			if(isAgainstPath){
				shouldAdvanceLeft=!shouldAdvanceLeft;
			}
			int countNotUsed=0;
			bool startedOnCellOne=false;
			if(colRowNext.Col==1){
				startedOnCellOne=true;
			}
			//Advance colrowNext to the next cell position.
			//The path, not the Maxillary First crossing rules inside TryAutoAdvanceLeft/Right, sets the direction here (setDirection:false).
			if(shouldAdvanceLeft) {
				colRowNext=TryAutoAdvanceLeft(colRowNext,section,setDirection:false,perioSequenceType);
				if(colRowNext==null) {
					return null;
				}
			}
			else {
				colRowNext=TryAutoAdvanceRight(colRowNext,section,setDirection:false,perioSequenceType,startedOnSkipped,countNotUsed);
				if(colRowNext==null) {
					return null;
				}
			}
			//25.4: the direction shown is the direction of entry (the path's, or the one chosen with the buttons), also during Backspace.
			if(setDirection) {
				SetDirectionIfChanged(enumCurrentDirectionForward);
			}
			PerioCell perioCellNext=GetPerioCellFromColRow(colRowNext);
			//TryAutoAdvanceLeft and TryAutoAdvanceRight are helper methods that get the next colrow position using the default auto advance path
			//1-16F -> 16-1L -> 32-17F -> 17-32L. The methods will not advance to the right(left when viewing the perio chart) when on the first position i.e 32L. 
			//We need to go to the next tooth if the previous path is not null and isReverse.
			//or if the sequence is mobility(only has the middle(facial) surface available for entry).
			PerioAdvancePos perioAdvancePosPrev=GetPerioAdvancePosFromList(perioAdvancePos,getNext:false,perioSequenceType,listPerioAdvancePoss);
			bool didStartOnOneOrAutoAdv = startedOnCellOne && colRowNext.Col==1 && !perioAdvancePos.IsFacial && perioAdvancePosPrev!=null;
			bool skipSameToothCheck=didStartOnOneOrAutoAdv || perioSequenceType==PerioSequenceType.Mobility;
			if(!skipSameToothCheck && perioCellSelected.ToothNum==perioCellNext.ToothNum && perioCellSelected.IsFacial==perioCellNext.IsFacial) {
				//Same tooth,different position. Return true. colorowNext was already set in TryAutoAdvanceLeft and TryAutoAdvanceRight
				return colRowNext;
			}
			//The colrow returned in TryAutoAdvanceLeft or TryAutoAdvanceRight is on a differnt tooth, get the next tooth from the listAutoAdvancePositions.
			if(isAgainstPath) {
				perioAdvancePosNext=perioAdvancePosPrev;//The next tooth should be the previous one.
			}
			if(perioAdvancePosNext==null) {
				//The end of the list. Set the return colrow equal to the initial colrow. No need to move.
				colRowNext=colRowSelected;
				return colRowNext;
			}
			//return the colrow for the next tooth in path.
			colRowNext=GetAutoAdvanceColRow(perioAdvancePosNext.ToothNum,perioAdvancePosNext.IsFacial,perioSequenceType,isAgainstPath);
			return colRowNext;
		}

		///<summary>Helper method that moves the current colrow to the left(when viewing the mouth and not the perio chart). When viewing the perio
		///chart, this will move the cell to the right. Returns null if not possible to advance.</summary>
		private ColRow TryAutoAdvanceLeft(ColRow colRowSelected,int section,bool setDirection,PerioSequenceType perioSequenceType) {
			ColRow colRowNext=colRowSelected;
			int newRow=0;
			int newSection=section;
			if(colRowNext.Col!=_perioCellArray.GetLength(0)-1) {//if not last column. standard advance with no jumping
				colRowNext=new ColRow(colRowNext.Col+1,colRowNext.Row);
				return colRowNext;
			}
			if(section==0) {
				newSection=1;
				newRow=GetTableRow(_idxExamSelected,newSection,perioSequenceType);
				if(newRow!=-1 && setDirection) {
					EnumCurrentDirection_=EnumCurrentDirection.Right;
					DirectionChangedRight?.Invoke(this,new EventArgs());
				}
			}
			else if(section==1) {//usually in reverse
				newSection=0;
				newRow=GetTableRow(_idxExamSelected,newSection,perioSequenceType);
				if(setDirection) {
					EnumCurrentDirection_=EnumCurrentDirection.Left;
					DirectionChangedLeft?.Invoke(this,new EventArgs());
				}
			}
			else if(section==2) {//usually in reverse
				newSection=3;
				newRow=GetTableRow(_idxExamSelected,newSection,perioSequenceType);
				if(setDirection) {
					EnumCurrentDirection_=EnumCurrentDirection.Left;
					DirectionChangedLeft?.Invoke(this,new EventArgs());
				}
			}
			else if(section==3) {
				newSection=2;
				newRow=GetTableRow(_idxExamSelected,newSection,perioSequenceType);
				if(newRow!=-1 && setDirection) {//25.4: the event was raised even when the direction did not change, so the buttons showed Right wrongly
					EnumCurrentDirection_=EnumCurrentDirection.Right;
					DirectionChangedRight?.Invoke(this,new EventArgs());
				}
			}
			if(newRow==-1) {//MGJ and mobility aren't present in all 4 sections, so can't loop normally
				if(_perioSequenceTypeArray[section][GetSectionRow(colRowNext.Row)]==PerioSequenceType.Mobility) {
					if(section==0) {
						newSection=3;
						colRowNext=new ColRow(1,GetTableRow(_idxExamSelected,newSection,PerioSequenceType.Mobility));
					}
					if(section==3) {
						return null;//end of sequence
					}
				}
				else if(_perioSequenceTypeArray[section][GetSectionRow(colRowNext.Row)]==PerioSequenceType.MGJ) {
					//section 0
					newSection=3;
					colRowNext=new ColRow(1,GetTableRow(_idxExamSelected,newSection,PerioSequenceType.MGJ));
				}
			}
			else {
				colRowNext=new ColRow(colRowNext.Col,newRow);
			}
			//this happens when we are about to move to the lower arch.  Section order is 1,2,4,3.
			bool hasAnyLowerTeeth = false;
			for(int i = 17;i<=32;++i) {
				if(!_listSkippedTeeth.Contains(i)) {
					hasAnyLowerTeeth = true;
				}
			}
			//We are tentatively in section 3 because of a while loop further up.
			if(section==3 && !hasAnyLowerTeeth) {
				return null;//end of sequence because no lower teeth.
			}
			return colRowNext;
		}

		///<summary>Helper method that moves the current colrow to the right(when viewing the mouth and not the perio chart). When viewing the perio
		///chart, this will move the cell to the left.</summary>
		private ColRow TryAutoAdvanceRight(ColRow colRowSelected,int section,bool setDirection,PerioSequenceType perioSequenceType,bool startedOnSkipped,int count) 
		{
			ColRow colRowNext=colRowSelected;
			int newSection=0;
			int newRow=0;
			int intTooth=GetToothNumCur(section);
			_shouldJumpBack=false;
			if(colRowNext.Col==1 && !startedOnSkipped) {//if first column
				if(section==0 && _listSkippedTeeth.Contains(1) && intTooth==1) {
					colRowNext=new ColRow(count+1,colRowNext.Row);
					return colRowNext;//tooth 1 is missing. Jump back.
				}
				else if(section==0) {//usually in reverse
					return null;//no jump.  This is the starting colrow.
				}
				else if(section==1) {
					newSection=3;
					newRow=GetTableRow(_idxExamSelected,newSection,perioSequenceType);
					if(setDirection) {
						EnumCurrentDirection_=EnumCurrentDirection.Left;
						DirectionChangedLeft?.Invoke(this,new EventArgs());
					}
				}
				else if(section==2 && _listSkippedTeeth.Contains(32)) {
					if(colRowNext.Col==1) {
						colRowNext=new ColRow(count+1,colRowNext.Row);
						return colRowNext;//tooth 32 is missing. Jump back.
					}
					else {
						return null;//probably should never happen.
					}
				}
				else if(section==2) {
					return null;//no jump.  End of all sequences.
				}
				else if(section==3) {//usually in reverse
					newSection=1;
					newRow=GetTableRow(_idxExamSelected,newSection,perioSequenceType);
					if(newRow!=-1 && setDirection) {
						EnumCurrentDirection_=EnumCurrentDirection.Right;
						DirectionChangedRight?.Invoke(this,new EventArgs());
					}
				}
				if(newRow==-1) {//MGJ and mobility aren't present in all 4 sections, so can't loop normally
					if(_perioSequenceTypeArray[section][GetSectionRow(colRowNext.Row)]==PerioSequenceType.Mobility) {
						if(section==3) {//usually in reverse
							newSection=0;
							colRowNext=new ColRow(1+16*3,GetTableRow(_idxExamSelected,newSection,PerioSequenceType.Mobility));
						}
					}
					else if(_perioSequenceTypeArray[section][GetSectionRow(colRowNext.Row)]==PerioSequenceType.MGJ) {
						//section 3. in reverse
						newSection=0;
						colRowNext=new ColRow(16*3,GetTableRow(_idxExamSelected,newSection,PerioSequenceType.MGJ));
					}
				}
				else {
					colRowNext=new ColRow(colRowNext.Col,newRow);
				}
			}
			//Check to see if tooth #16 is missing.
			else if(section==1 && colRowNext.Col==1 && startedOnSkipped) {
				//Tooth 16 is missing so we need to jump down to section 3 (tooth 32) and start going the other direction.
				newSection=3;
				colRowNext=new ColRow(1,GetTableRow(_idxExamSelected,newSection,perioSequenceType));
				if(setDirection) {
					EnumCurrentDirection_=EnumCurrentDirection.Left;
					DirectionChangedLeft?.Invoke(this,new EventArgs());
				}
			}
			else if((section==0 && _listSkippedTeeth.Contains(1)) //skipped tooth 1 on facial side
				|| (section==2 && _listSkippedTeeth.Contains(32)) //skipped tooth 32 on lingual side
				|| (section==3 && _listSkippedTeeth.Contains(32)) //skipped tooth 32 on facial side
				|| (section==3 && _listSkippedTeeth.Count==32)) //skipped all teeth and are on last row
			{
				_shouldJumpBack=true;//jump back to last non missing tooth
				if(section==2 && colRowNext.Col==1) {
					return null;//manually clicking on missing tooth 32 and entering data
				}
				else if(section==0 && colRowNext.Col==1) {
					return null;//manually clicking on missing tooth 1 and entering data
				}
				else if(section==3 && colRowNext.Col==1) {
					return null;//stop on first tooth
				}
				//this happens when we are about to move to the lower arch.  Section order is 1,2,4,3.
				bool hasAnyLowerTeeth = false;
				for(int i = 17;i<=32;++i) {
					if(!_listSkippedTeeth.Contains(i)) {
						hasAnyLowerTeeth = true;
					}
				}
				if(section == 3 && !hasAnyLowerTeeth) {
					return null;
				}
				else {
					colRowNext=new ColRow(colRowNext.Col-1,colRowNext.Row);//standard advance
				}
			}
			else {//standard advance with no jumping
				colRowNext=new ColRow(colRowNext.Col-1,colRowNext.Row);
			}
			return colRowNext;
		}
		#endregion Methods - Perio Advance

		#region Nested classes
		public struct PerioMeasureItem {
			public PerioMeasureItem(PerioSequenceType seqType,int toothNum) {
				this.SeqType=seqType;
				this.ToothNum=toothNum;
			}
			public PerioSequenceType SeqType;
			public int ToothNum;
		}
		#endregion Nested classes
	}

	#region Enums
	///<summary>What the save while charting did.</summary>
	public enum PerioAutoSaveResult {
		///<summary>Nothing to save.</summary>
		None,
		Saved,
		///<summary>Another user changed the exam: everything shown is in a new exam now.</summary>
		SavedAsNew,
		///<summary>The same, but the new exam waits until the user has finished what they are doing.</summary>
		Waiting,
	}

	///<summary>Mesial, Middle, Distal. So one of the 3 surfaces on either facial or lingual of a tooth.</summary>
	public enum EnumPerioMMidD {
		///<summary>The surface of the tooth facing the front center of the mouth.</summary>
		Mesial,
		///<summary>The middle face of a tooth rather than the mesial or distal. Either F or L.</summary>
		Middle,
		///<summary>The surface of the tooth facing the back of the mouth.</summary>
		Distal,
	}

	public enum EnumAdvanceSequence {
		///<summary>0</summary>
		MaxFirst, 
		///<summary>1</summary>
		FacialsFirst
	}

	///<summary>Patient's left and right, not as looking at the screen.</summary>
	public enum EnumCurrentDirection {
		///<summary>0</summary>
		Left, 
		///<summary>1</summary>
		Right
	}
	#endregion Enums

	#region external classes
	///<summary>6 cells get combined together for a single PerioMeasure db entry.</summary>
	public struct PerioCell{
		///<summary>The value (number) to display for this exam. Overwrites any oldText from previous exams.</summary>
		public string Text;
		///<summary>None, blood, pus, or both</summary>
		public BleedingFlags Bleeding;
		///<summary>Values from previous exams. Slightly greyed out.</summary>
		public string OldText;
		public int ToothNum;
		///<summary></summary>
		public int ProbingPosition;
		public bool IsFacial;
	}

	public class PerioAdvancePos {
		public int ToothNum;
		public bool IsFacial;
		public EnumCurrentDirection EnumCurrentDirection2;//the name we want is already taken
		//We will probably add 3 areas of tooth for each pos, so 16x4x3
		//We will probably add PerioSequenceType which is necessary for conversion to RowCol
		//We will also add methods to deterministically convert back and forth between PerioAdvancePos and ColRow.
		//We probably also need to convert back and forth with PerioCell.

		public PerioAdvancePos(int toothNum,bool isFacial,EnumCurrentDirection enumCurrentDirection) {
			ToothNum=toothNum;
			IsFacial=isFacial;
			EnumCurrentDirection2=enumCurrentDirection;
		}

		///<summary>Generates and returns list of PerioAdvancePos in order specified by the passed in EnumAdvanceSequence</summary>
		public static List<PerioAdvancePos> GetPath(EnumAdvanceSequence enumAdvanceSequence){
			List<PerioAdvancePos> listPerioAdvancePoss=new List<PerioAdvancePos>();
			switch(enumAdvanceSequence){
				case EnumAdvanceSequence.FacialsFirst:
					//1-16F
					listPerioAdvancePoss.AddRange(GeneratePathRange(1,16,isFacial:true,EnumCurrentDirection.Left));
					//17-32F
					listPerioAdvancePoss.AddRange(GeneratePathRange(17,32,isFacial:true,EnumCurrentDirection.Right));
					//32-17L
					listPerioAdvancePoss.AddRange(GeneratePathRange(32,17,isFacial:false,EnumCurrentDirection.Left));
					//16-1L
					listPerioAdvancePoss.AddRange(GeneratePathRange(16,1,isFacial:false,EnumCurrentDirection.Right));
					break;
				case(EnumAdvanceSequence.MaxFirst):
				default:
					//1-16F
					listPerioAdvancePoss.AddRange(GeneratePathRange(1,16,isFacial:true,EnumCurrentDirection.Left));
					//16-1L
					listPerioAdvancePoss.AddRange(GeneratePathRange(16,1,isFacial:false,EnumCurrentDirection.Right));
					//32-17F
					listPerioAdvancePoss.AddRange(GeneratePathRange(32,17,isFacial:true,EnumCurrentDirection.Left));
					//17-32L
					listPerioAdvancePoss.AddRange(GeneratePathRange(17,32,isFacial:false,EnumCurrentDirection.Right));
					break;
			}
			return listPerioAdvancePoss;
		}

		///<summary>Helper method for generating ranges of PerioAdvancePositions for the 4 sections in the path (1-16F,1-16L,17-32L,17-32F)</summary>
		private static List<PerioAdvancePos> GeneratePathRange(int startTooth,int stopTooth,bool isFacial,EnumCurrentDirection enumCurrentDirection)
		{
			List<int> listToothNumbers=GenerateToothRange(startTooth,stopTooth);
			List<PerioAdvancePos> listPerioAdvancePoss=new List<PerioAdvancePos>();
			for(int i=0;i<listToothNumbers.Count;i++){
						PerioAdvancePos perioAdvancePos=new PerioAdvancePos(listToothNumbers[i],isFacial,enumCurrentDirection);
						listPerioAdvancePoss.Add(perioAdvancePos);
					}
			return listPerioAdvancePoss;
		}

		///<summary>Helper method for generating lists of PerioAdvancePos. Returns list of ints for tooth nums from provided start to stop.</summary>
		private static List<int> GenerateToothRange(int intStart,int intStop){
			List<int> listToothNumbers=new List<int>();
			if(intStart>intStop) {//example 32-17
				for(int i=intStart;i>=intStop;i--){
					listToothNumbers.Add(i);
				}
				return listToothNumbers;
			}
			for(int i=intStart;i<=intStop;i++){//example 1,16 will include both 1 and 16.
				listToothNumbers.Add(i);
			}
			return listToothNumbers;
		}
	}
	#endregion external classes
}