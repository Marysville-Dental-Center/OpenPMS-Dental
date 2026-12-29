// The owner's rule of 2026-12-22 (docs/decisions/owner-questions.md): drawing on an image needs Image Edit, and Signed Image Edit on a signed image,
// in every way a drawing is added, changed or deleted; and which drawings the tools leave alone: those that are not shown, and an AI finding's words and the
// finding itself (docs/specs/api-images-forms.md, bugs 81 to 84); and that a text, its box and what is under the mouse are the same at any scale of the
// monitor (opt-in pictures: OPMS_DRAWING_GALLERY names the folder). The Imaging module's display, built in memory and never shown, on a scratch database;
// images are stored in the database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ImageDrawPermissionDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const OpenPmsDentalBusiness.Pearl.EnumCategoryOD LAYER=OpenPmsDentalBusiness.Pearl.EnumCategoryOD.Calculus;
		private Patient _patient=new Patient();
		private Userod? _userodBefore;
		private bool _isPearlEnabledBefore;

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			_patient=PatientT.CreatePatient(suffix:"Draw",lName:"Sample",fName:"Jane");
			_isPearlEnabledBefore=Programs.IsEnabled(ProgramName.Pearl);
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
			EnablePearl(_isPearlEnabledBefore);
		}

		private static void EnablePearl(bool isEnabled) {
			OpenPmsDentalBusiness.Program program=Programs.GetCur(ProgramName.Pearl);
			if(program.Enabled==isEnabled) {
				return;
			}
			program.Enabled=isEnabled;
			Programs.Update(program);
			Cache.Refresh(InvalidType.Programs);
		}

		private static void LogInWith(params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroupT.CreateUserGroup("Draw test group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		///<summary>An image with a line from 20,20 to 60,20, a text at 20,60 and a scale.</summary>
		private Document NewImage(bool isSigned) {
			using Bitmap bitmap=new Bitmap(100,100);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			Document document=ImageStore.Import(memoryStream.ToArray(),Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,ImageType.Photo,_patient,"image/png",".png");
			if(isSigned) {
				Document documentOld=document.Copy();
				document.Signature="synthetic-signature";
				Documents.Update(document,documentOld);
			}
			ImageDraw imageDrawLine=new ImageDraw { DocNum=document.DocNum,DrawType=ImageDrawType.Line,ColorDraw=Color.Red,DrawText="" };
			imageDrawLine.SetDrawingSegment(new List<PointF> { new PointF(20,20),new PointF(60,20) });
			ImageDraws.Insert(imageDrawLine);
			ImageDraw imageDrawText=new ImageDraw { DocNum=document.DocNum,DrawType=ImageDrawType.Text,ColorDraw=Color.Red,ColorBack=Color.White,FontSize=20 };
			imageDrawText.SetLocAndText(new Point(20,60),"Words");
			ImageDraws.Insert(imageDrawText);
			ImageDraws.Insert(new ImageDraw { DocNum=document.DocNum,DrawType=ImageDrawType.ScaleValue,DrawingSegment="10 1 mm",DrawText="" });
			return Documents.GetByNum(document.DocNum);
		}

		private static string Drawings(long docNum) {
			return string.Join(";",ImageDraws.RefreshForDoc(docNum).OrderBy(x => x.ImageDrawNum).Select(x => x.ImageDrawNum+" "+x.DrawType+" "+x.DrawingSegment+" "+x.DrawText+" "
				+x.ColorDraw.ToArgb()));
		}

		///<summary>In each drawing mode: a press on the line, a drag and a release, then the same on empty image, then a double click on the text. Returns
		///the messages shown.</summary>
		private List<string> DrawEverywhere(Document document) {
			return OnDisplay(document,controlImageDisplay => {
				foreach(EnumDrawMode enumDrawMode in new[] { EnumDrawMode.Pen,EnumDrawMode.Polygon,EnumDrawMode.LineEditPoints,EnumDrawMode.Line,EnumDrawMode.ChangeColor,
					EnumDrawMode.Text,EnumDrawMode.LineMeasure,EnumDrawMode.LineSetScale,EnumDrawMode.Eraser })
				{
					controlImageDisplay.SetDrawMode(enumDrawMode);
					Press(controlImageDisplay,new PointF(20,20),new PointF(30,40));
					Press(controlImageDisplay,new PointF(80,80),new PointF(90,95));
				}
				controlImageDisplay.SetDrawMode(EnumDrawMode.Text);
				Mouse(controlImageDisplay,"panelMain_MouseDown",new PointF(25,65));
				Mouse(controlImageDisplay,"panelMain_MouseMove",new PointF(45,75));
				Mouse(controlImageDisplay,"panelMain_MouseUp",new PointF(45,75));
				Mouse(controlImageDisplay,"panelMain_MouseDoubleClick",new PointF(45,75));
			});
		}

		///<summary>The action on the display with the image. Returns the messages shown.</summary>
		private List<string> OnDisplay(Document document,Action<ControlImageDisplay> action,bool showOwn=true,bool showFindings=true,bool isLayerChosen=true) {
			return WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(400,400) };
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,ColorFore=Color.Blue,ColorTextBack=Color.Yellow,Size=new Size(300,300) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.CreateControl();
				controlImageDisplay.SetShowDrawings(showOwn,showFindings,isLayerChosen ? new List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD> { LAYER }
					: new List<OpenPmsDentalBusiness.Pearl.EnumCategoryOD>());
				controlImageDisplay.SetDocumentShowing(0,document);
				SelectDocument(controlImageDisplay,document.DocNum);
				WindowRig.WaitForPictures(controlImageDisplay);
				controlImageDisplay.ZoomSliderValue=100;
				controlImageDisplay.SetCropPanAdj(EnumCropPanAdj.Pan);//as the Draw button does; in Crop, the crop's own check would answer first
				Assert.IsTrue(controlImageDisplay.IsBitmapShowing(),"The picture is shown.");
				action(controlImageDisplay);
			});
		}

		///<summary>SelectTreeNode2 of the document. By reflection: its argument's type is in WpfControlsOD, which this project does not reference.</summary>
		private static void SelectDocument(ControlImageDisplay controlImageDisplay,long docNum) {
			MethodInfo methodInfo=typeof(ControlImageDisplay).GetMethod("SelectTreeNode2",FLAGS)!;
			Type typeNode=methodInfo.GetParameters()[0].ParameterType;
			object nodeType=Enum.Parse(typeNode.GetField("NodeType")!.FieldType,"Document");
			methodInfo.Invoke(controlImageDisplay,new object?[] { Activator.CreateInstance(typeNode,nodeType,docNum),"" });
		}

		private static void Press(ControlImageDisplay controlImageDisplay,PointF pointFrom,PointF pointTo) {
			Mouse(controlImageDisplay,"panelMain_MouseDown",pointFrom);
			Mouse(controlImageDisplay,"panelMain_MouseMove",pointTo);
			Mouse(controlImageDisplay,"panelMain_MouseUp",pointTo);
		}

		///<summary>At a point of the image: the point of the panel that the display itself reads as that point, found by its own conversion.</summary>
		private static void Mouse(ControlImageDisplay controlImageDisplay,string method,PointF pointImage) {
			Point pointPanel=ToPanel(controlImageDisplay,pointImage);
			typeof(ControlImageDisplay).GetMethod(method,FLAGS)!.Invoke(controlImageDisplay,new object?[] { null,new MouseEventArgs(MouseButtons.Left,1,pointPanel.X,pointPanel.Y,0) });
		}

		private static Point ToPanel(ControlImageDisplay controlImageDisplay,PointF pointImage) {
			MethodInfo methodInfoConvert=typeof(ControlImageDisplay).GetMethod("ControlPointToBitmapPointF",FLAGS)!;
			PointF Convert(int x,int y) {
				return (PointF)methodInfoConvert.Invoke(controlImageDisplay,new object[] { new Point(x,y) })!;
			}
			PointF point0=Convert(0,0);
			PointF point1=Convert(100,100);
			return new Point((int)Math.Round((pointImage.X-point0.X)*100/(point1.X-point0.X)),(int)Math.Round((pointImage.Y-point0.Y)*100/(point1.Y-point0.Y)));
		}

		[TestMethod]
		public void WithoutImageEdit_NoToolChangesAnything() {
			Document document=NewImage(isSigned:false);
			string drawings=Drawings(document.DocNum);
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageCreate);
			List<string> listMessages=DrawEverywhere(document);
			Assert.AreEqual(drawings,Drawings(document.DocNum));
			Assert.IsTrue(listMessages.Count>0 && listMessages.All(x => x.Contains("Not authorized") || x.Contains("Image Edit")),string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void OnASignedImage_ImageEditIsNotEnough() {
			Document document=NewImage(isSigned:true);
			string drawings=Drawings(document.DocNum);
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			DrawEverywhere(document);
			Assert.AreEqual(drawings,Drawings(document.DocNum));
		}

		[TestMethod]
		public void WithThePermissions_TheToolsWork_AlsoOnASignedImage() {
			foreach(bool isSigned in new[] { false,true }) {
				Document document=NewImage(isSigned);
				string drawings=Drawings(document.DocNum);
				LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit,EnumPermType.SignedImageEdit);
				DrawEverywhere(document);
				Assert.AreNotEqual(drawings,Drawings(document.DocNum),"So the tests above drew for real.");
				Assert.IsTrue(ImageDraws.RefreshForDoc(document.DocNum).Any(x => x.DrawType==ImageDrawType.Pen));
			}
		}

		#region What the tools leave alone
		///<summary>An AI finding on the image: a line through these points, or a text when there is only one.</summary>
		private static long AddFinding(long docNum,params PointF[] arrayPoints) {
			ImageDraw imageDraw=new ImageDraw { DocNum=docNum,DrawType=ImageDrawType.Line,ImageAnnotVendor=EnumImageAnnotVendor.Pearl,ColorDraw=Color.Lime,DrawText="",
				Details="Synthetic finding",PearlLayer=LAYER };
			if(arrayPoints.Length==1) {
				imageDraw.DrawType=ImageDrawType.Text;
				imageDraw.SetLocAndText(Point.Round(arrayPoints[0]),"3.2mm; mesial");
			}
			else {
				imageDraw.SetDrawingSegment(arrayPoints.ToList());
			}
			return ImageDraws.Insert(imageDraw);
		}

		private static ImageDraw GetDrawing(long docNum,long imageDrawNum) {
			return ImageDraws.RefreshForDoc(docNum).Single(x => x.ImageDrawNum==imageDrawNum);
		}

		private static void ClickWithShift(ControlImageDisplay controlImageDisplay,PointF pointF) {
			byte[] arrayKeysBefore=new byte[256];
			Assert.IsTrue(GetKeyboardState(arrayKeysBefore));
			byte[] arrayKeys=(byte[])arrayKeysBefore.Clone();
			arrayKeys[(int)Keys.ShiftKey]=0x80;
			Assert.IsTrue(SetKeyboardState(arrayKeys));//of this thread only
			try {
				Assert.AreEqual(Keys.Shift,Control.ModifierKeys);
				Press(controlImageDisplay,pointF,pointF);
			}
			finally {
				SetKeyboardState(arrayKeysBefore);
			}
		}

		///<summary>Bug 81: taking a point from a line of two deletes the line. Not so an AI finding, which the eraser leaves too.</summary>
		[TestMethod]
		public void EditPoints_WithShift_DeletesTheUsersLine_NeverAFinding() {
			EnablePearl(true);
			Document document=NewImage(isSigned:false);
			long numTwo=AddFinding(document.DocNum,new PointF(20,80),new PointF(60,80));
			long numThree=AddFinding(document.DocNum,new PointF(20,95),new PointF(40,95),new PointF(80,95));
			long numOwn=ImageDraws.RefreshForDoc(document.DocNum).Single(x => x.DrawType==ImageDrawType.Line && x.ImageAnnotVendor==EnumImageAnnotVendor.OpenDental).ImageDrawNum;
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			List<string> listMessages=OnDisplay(document,x => {
				x.SetDrawMode(EnumDrawMode.LineEditPoints);
				ClickWithShift(x,new PointF(20,80));
				Assert.AreEqual("20,80;60,80",GetDrawing(document.DocNum,numTwo).DrawingSegment,"Nothing happened to the finding.");
				ClickWithShift(x,new PointF(40,95));
				Assert.AreEqual("20,95;80,95",GetDrawing(document.DocNum,numThree).DrawingSegment,"One of three points can be taken away.");
				ClickWithShift(x,new PointF(20,20));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			CollectionAssert.DoesNotContain(ImageDraws.RefreshForDoc(document.DocNum).Select(x => x.ImageDrawNum).ToList(),numOwn,"The user's own line is deleted.");
		}

		///<summary>Each tool that changes, moves or deletes a drawing, on a line at 20,y and a text at 20,yText. Returns the numbers of the drawings that it found.</summary>
		private List<string> UseTools(Document document,float y,float yText,bool showOwn=true,bool showFindings=true,bool isLayerChosen=true) {
			string Read() => Drawings(document.DocNum);
			List<string> listFound=new List<string>();
			OnDisplay(document,x => {
				string drawings=Read();
				void Note(string tool) {
					string drawingsNow=Read();
					if(drawingsNow!=drawings) {
						listFound.Add(tool);
					}
					drawings=drawingsNow;
				}
				x.SetDrawMode(EnumDrawMode.Text);
				if((int)typeof(ControlImageDisplay).GetMethod("HitTestText",FLAGS)!.Invoke(x,new object[] { ToPanel(x,new PointF(24,yText+4)) })!!=-1) {
					listFound.Add("Text");
				}
				x.SetDrawMode(EnumDrawMode.LineEditPoints);
				Press(x,new PointF(20,y),new PointF(20,y+1));
				Note("Edit Points");
				x.SetDrawMode(EnumDrawMode.ChangeColor);
				Press(x,new PointF(40,y),new PointF(40,y));
				Note("Color of a line");
				Press(x,new PointF(24,yText+4),new PointF(24,yText+4));
				Note("Color of a text");
				x.SetDrawMode(EnumDrawMode.Eraser);
				Press(x,new PointF(40,y),new PointF(40,y));
				Note("Eraser on a line");
				Press(x,new PointF(24,yText+4),new PointF(24,yText+4));
				Note("Eraser on a text");
			},showOwn,showFindings,isLayerChosen);
			return listFound;
		}

		///<summary>Bug 84: a drawing that was not on the screen was moved, coloured and erased all the same.</summary>
		[TestMethod]
		public void TheUsersOwnDrawings_Hidden_NoToolFindsThem() {
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			Document document=NewImage(isSigned:false);
			Assert.AreEqual("",string.Join(",",UseTools(document,20,60,showOwn:false)));
			Assert.AreEqual("Text,Edit Points,Color of a line,Color of a text,Eraser on a line,Eraser on a text",string.Join(",",UseTools(document,20,60)),"Shown, each does.");
		}

		[TestMethod]
		public void Findings_Hidden_NoToolFindsThem() {
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			EnablePearl(true);
			Document document=NewImage(isSigned:false);
			ImageDraws.DeleteByDocNum(document.DocNum);
			AddFinding(document.DocNum,new PointF(20,20),new PointF(60,20));
			AddFinding(document.DocNum,new PointF(20,60));
			Assert.AreEqual("",string.Join(",",UseTools(document,20,60,showFindings:false)),"All findings are hidden.");
			Assert.AreEqual("",string.Join(",",UseTools(document,20,60,isLayerChosen:false)),"Their layer is hidden.");
			EnablePearl(false);
			Assert.AreEqual("",string.Join(",",UseTools(document,20,60)),"The service is off.");
			EnablePearl(true);
			Assert.AreEqual("Text,Edit Points,Color of a line,Color of a text",string.Join(",",UseTools(document,20,60)),"Shown, each does but the eraser, which leaves findings.");
		}

		///<summary>What is drawn while the user's own drawings are hidden is stored, as before.</summary>
		[TestMethod]
		public void ANewDrawing_WhileTheUsersOwnAreHidden_IsStored() {
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			Document document=NewImage(isSigned:false);
			string drawings=Drawings(document.DocNum);
			OnDisplay(document,x => {
				foreach(EnumDrawMode enumDrawMode in new[] { EnumDrawMode.Pen,EnumDrawMode.Polygon,EnumDrawMode.Line }) {
					x.SetDrawMode(enumDrawMode);
					Mouse(x,"panelMain_MouseDown",new PointF(60,20));//where a hidden line ends: it is not made longer
					Mouse(x,"panelMain_MouseMove",new PointF(70,40));
					Mouse(x,"panelMain_MouseMove",new PointF(90,45));
					Mouse(x,"panelMain_MouseUp",new PointF(90,45));
				}
			},showOwn:false);
			StringAssert.StartsWith(Drawings(document.DocNum),drawings,"The hidden ones are as they were.");
			List<ImageDraw> listImageDraws=ImageDraws.RefreshForDoc(document.DocNum);
			Assert.AreEqual(1,listImageDraws.Count(x => x.DrawType==ImageDrawType.Pen));
			Assert.AreEqual(1,listImageDraws.Count(x => x.DrawType==ImageDrawType.Polygon));
			Assert.AreEqual(2,listImageDraws.Count(x => x.DrawType==ImageDrawType.Line));
		}

		///<summary>Bugs 82 and 83: of an AI finding's text the place and the colours can be changed, not the words, and it cannot be deleted.</summary>
		[TestMethod]
		public void EditText_OfAFinding_KeepsItsWords_AndCannotDeleteIt() {
			EnablePearl(true);
			Document document=NewImage(isSigned:false);
			long numFinding=AddFinding(document.DocNum,new PointF(20,80));
			long numOwn=ImageDraws.RefreshForDoc(document.DocNum).Single(x => x.DrawType==ImageDrawType.Text && x.ImageAnnotVendor==EnumImageAnnotVendor.OpenDental).ImageDrawNum;
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			foreach(long imageDrawNum in new[] { numFinding,numOwn }) {
				bool isFinding=imageDrawNum==numFinding;
				int countWindows=0;
				ExceptionDispatchInfo? exceptionDispatchInfo=null;
				void Edit(FrmImageDrawEdit frmImageDrawEdit) {
					WpfControls.UI.TextBox textDrawText=WindowRig.Get<WpfControls.UI.TextBox>(frmImageDrawEdit,"textDrawText");
					Assert.AreEqual(isFinding ? "3.2mm; mesial" : "Words",textDrawText.Text);
					Assert.AreEqual(isFinding,textDrawText.ReadOnly);
					Assert.AreEqual(!isFinding,WindowRig.Get<WpfControls.UI.Button>(frmImageDrawEdit,"butDelete").IsEnabled);
					textDrawText.Text="Other words";
					WindowRig.Get<WpfControls.UI.TextVInt>(frmImageDrawEdit,"textLocX").Value=33;
					WindowRig.Get<WpfControls.UI.Panel>(frmImageDrawEdit,"panelColor").ColorBack=System.Windows.Media.Colors.Blue;
					WindowRig.Call(frmImageDrawEdit,"butSave_Click");
				}
				List<string> listMessages=WindowRig.Run(() => {
					FrmImageDrawEdit frmImageDrawEdit=new FrmImageDrawEdit { ImageDrawCur=GetDrawing(document.DocNum,imageDrawNum),ZoomVal=100 };
					frmImageDrawEdit.Shown+=(sender,e) => {
						try {
							Edit(frmImageDrawEdit);
						}
						catch(Exception ex) {//said by the test, not by a window
							exceptionDispatchInfo=ExceptionDispatchInfo.Capture(ex);
							frmImageDrawEdit.IsDialogCancel=true;
						}
					};
					bool isSaved=frmImageDrawEdit.ShowDialog();
					exceptionDispatchInfo?.Throw();
					Assert.IsTrue(isSaved);
				},form => countWindows++==0);//the window itself; a message is closed
				Assert.IsTrue(countWindows<=1,string.Join(" | ",listMessages));
				ImageDraw imageDraw=GetDrawing(document.DocNum,imageDrawNum);
				Assert.AreEqual(isFinding ? "33,80;3.2mm; mesial" : "33,60;Other words",imageDraw.DrawText);
				Assert.AreEqual(Color.Blue.ToArgb(),imageDraw.ColorDraw.ToArgb());
			}
		}
		#endregion What the tools leave alone

		#region At any scale of the monitor
		private const string DETAILS="Synthetic finding: calculus on the mesial side of the second tooth, moderate, to be looked at again at the next visit.";

		private static void SetField(ControlImageDisplay controlImageDisplay,string field,object? value) {
			typeof(ControlImageDisplay).GetField(field,FLAGS)!.SetValue(controlImageDisplay,value);
		}

		///<summary>What the display paints: on a graphics of 96 dots per inch, or on one of a screen at this scale.</summary>
		private static Bitmap Paint(ControlImageDisplay controlImageDisplay,float dpi) {
			Control panelMain=(Control)typeof(ControlImageDisplay).GetField("panelMain",FLAGS)!.GetValue(controlImageDisplay)!;
			Bitmap bitmap=new Bitmap(panelMain.Width,panelMain.Height);
			bitmap.SetResolution(dpi,dpi);
			using Graphics g=Graphics.FromImage(bitmap);
			typeof(ControlImageDisplay).GetMethod("panelMain_Paint",FLAGS)!.Invoke(controlImageDisplay,new object?[] { null,new PaintEventArgs(g,new Rectangle(Point.Empty,bitmap.Size)) });
			return bitmap;
		}

		private static string GetPixels(Bitmap bitmap) {
			return string.Join(" ",Enumerable.Range(0,bitmap.Width*bitmap.Height).Select(x => bitmap.GetPixel(x%bitmap.Width,x/bitmap.Width).ToArgb().ToString("x")));
		}

		///<summary>GDI+ measures a text as large as it draws it on the same graphics, whatever the scale: the box was enlarged by the monitor's scale once more.</summary>
		[TestMethod]
		public void ATextAndAMeasurement_HaveTheSameBox_AtAnyScaleOfTheMonitor() {
			Document document=NewImage(isSigned:false);
			string folder=Environment.GetEnvironmentVariable("OPMS_DRAWING_GALLERY")??"";
			List<string> listPixels=new List<string>();
			foreach(float scale in new[] { 1f,1.25f,1.5f }) {
				OnDisplay(document,x => {
					x.LayoutManager.SetScaleMS(scale);
					SetField(x,"_stringMeasure","4.2 mm");
					SetField(x,"_pointMeasureText",new Point(30,30));
					using Bitmap bitmap=Paint(x,96);
					listPixels.Add(GetPixels(bitmap));
					if(folder!="") {
						Directory.CreateDirectory(folder);
						using Bitmap bitmapOfScreen=Paint(x,96*scale);
						bitmapOfScreen.Save(Path.Combine(folder,"drawing-"+(int)(scale*100)+".png"),ImageFormat.Png);
					}
				});
			}
			StringAssert.Contains(listPixels[0],Color.Yellow.ToArgb().ToString("x"),"The measurement is drawn.");
			StringAssert.Contains(listPixels[0],Color.White.ToArgb().ToString("x"));
			Assert.IsTrue(listPixels[1]==listPixels[0],"125%");
			Assert.IsTrue(listPixels[2]==listPixels[0],"150%");
		}

		///<summary>The number of an empty place in a mount stands in its middle, and the program's zoom, which does not enlarge the mount, does not change it.</summary>
		[TestMethod]
		public void TheNumberOfAnEmptySlot_IsInItsMiddle_AtAnyScale() {
			foreach(Size size in new[] { new Size(120,90),new Size(90,120) }) {
				List<string> listPixels=new List<string>();
				foreach((float scale,int zoom) in new[] { (1f,100),(1.5f,100),(1f,150) }) {
					WindowRig.Run(() => {
						using ControlImageDisplay controlImageDisplay=new ControlImageDisplay();
						controlImageDisplay.LayoutManager.SetScaleMS(scale);
						controlImageDisplay.LayoutManager.ZoomTest=zoom;
						SetField(controlImageDisplay,"_listMountItems",new List<MountItem> { new MountItem { ItemOrder=1,Width=size.Width,Height=size.Height } });
						SetField(controlImageDisplay,"_bitmapArrayShowing",new Bitmap[1]);
						SetField(controlImageDisplay,"_documentArrayShowing",new Document[1]);
						using Bitmap bitmap=new Bitmap(size.Width,size.Height);
						bitmap.SetResolution(96,96);
						using(Graphics g=Graphics.FromImage(bitmap)) {
							typeof(ControlImageDisplay).GetMethod("DrawMountOneBigNumber",FLAGS)!.Invoke(controlImageDisplay,new object[] { g,0 });
						}
						listPixels.Add(GetPixels(bitmap));
					});
				}
				Assert.IsTrue(listPixels[0].Split(' ').Any(x => x!="0"),"The number is drawn.");
				Assert.IsTrue(listPixels[1]==listPixels[0],size+" at 150% of the monitor");
				Assert.IsTrue(listPixels[2]==listPixels[0],size+" at 150% of the program's zoom");
			}
		}

		///<summary>Beside a text is not on it: at 150% the tools took hold of it from far to its right.</summary>
		[TestMethod]
		public void OnlyWhereATextIsDrawn_TheToolsFindIt_AtAnyScale() {
			LogInWith(EnumPermType.ImagingModule,EnumPermType.ImageEdit);
			foreach((float scale,int zoom) in new[] { (1f,100),(1.25f,100),(1.5f,100),(1f,150) }) {
				string name=scale+", "+zoom+"%";
				Document document=NewImage(isSigned:false);
				OnDisplay(document,x => {
					x.LayoutManager.SetScaleMS(scale);
					x.LayoutManager.ZoomTest=zoom;
					SizeF sizeF;
					using(Graphics g=x.CreateGraphics()) {
						using Font font=new Font(FontFamily.GenericSansSerif,20);
						sizeF=g.MeasureString("Words",font);
					}
					PointF pointInside=new PointF(20+sizeF.Width-6,60+sizeF.Height-6);
					PointF[] arrayPointsBeside=new[] { new PointF(20+sizeF.Width+6,62),new PointF(24,60+sizeF.Height+6) };
					int Hit(PointF pointF) => (int)typeof(ControlImageDisplay).GetMethod("HitTestText",FLAGS)!.Invoke(x,new object[] { ToPanel(x,pointF) })!;
					x.SetDrawMode(EnumDrawMode.Text);
					Assert.AreNotEqual(-1,Hit(pointInside),name);
					string drawings=Drawings(document.DocNum);
					foreach(PointF pointF in arrayPointsBeside) {
						Assert.AreEqual(-1,Hit(pointF),name);
						foreach(EnumDrawMode enumDrawMode in new[] { EnumDrawMode.ChangeColor,EnumDrawMode.Eraser }) {
							x.SetDrawMode(enumDrawMode);
							Press(x,pointF,pointF);
							Assert.AreEqual(drawings,Drawings(document.DocNum),name+" "+enumDrawMode);
						}
						x.SetDrawMode(EnumDrawMode.Text);
					}
					x.SetDrawMode(EnumDrawMode.ChangeColor);
					Press(x,pointInside,pointInside);
					Assert.AreNotEqual(drawings,Drawings(document.DocNum),name+": its color changes.");
					x.SetDrawMode(EnumDrawMode.Eraser);
					Press(x,pointInside,pointInside);
					Assert.IsFalse(ImageDraws.RefreshForDoc(document.DocNum).Any(y => y.DrawType==ImageDrawType.Text),name+": it is erased.");
				});
			}
		}

		///<summary>The words of a finding under the mouse: their panel holds them, and is not larger than they need.</summary>
		[TestMethod]
		public void ThePanelWithAFindingsWords_FitsThem_AtAnyScale() {
			EnablePearl(true);
			LogInWith(EnumPermType.ImagingModule);
			Document document=NewImage(isSigned:false);
			ImageDraw imageDraw=GetDrawing(document.DocNum,AddFinding(document.DocNum,new PointF(20,75),new PointF(80,75),new PointF(80,95),new PointF(20,95)));
			imageDraw.Details=DETAILS;
			ImageDraws.Update(imageDraw);
			string folder=Environment.GetEnvironmentVariable("OPMS_DRAWING_GALLERY")??"";
			foreach(float scale in new[] { 1f,1.25f,1.5f }) {
				OnDisplay(document,x => {
					x.LayoutManager.SetScaleMS(scale);
					Mouse(x,"panelMain_MouseMove",new PointF(50,85));
					Control panelHover=(Control)typeof(ControlImageDisplay).GetField("panelHover",FLAGS)!.GetValue(x)!;
					Control labelHover=(Control)typeof(ControlImageDisplay).GetField("labelHover",FLAGS)!.GetValue(x)!;
					Assert.AreEqual(DETAILS,labelHover.Text,"The finding is under the mouse.");
					SizeF sizeF;
					using(Graphics g=x.CreateGraphics()) {
						sizeF=g.MeasureString(DETAILS,labelHover.Font,(int)Math.Round(300*scale));
					}
					Assert.IsTrue(panelHover.Width<=sizeF.Width+12*scale && panelHover.Height<=sizeF.Height+12*scale,scale+": "+panelHover.Size+" for "+sizeF);
					Size sizeText=TextRenderer.MeasureText(DETAILS,labelHover.Font,new Size(labelHover.Width,10000),TextFormatFlags.WordBreak);
					Assert.IsTrue(sizeText.Height<=labelHover.Height+labelHover.Font.Height/4 && labelHover.Right<=panelHover.Width && labelHover.Bottom<=panelHover.Height,
						scale+": the words need "+sizeText+", the label has "+labelHover.Bounds+" in "+panelHover.Size);
					if(folder!="") {
						Directory.CreateDirectory(folder);
						using Bitmap bitmap=new Bitmap(panelHover.Width,panelHover.Height);
						panelHover.DrawToBitmap(bitmap,new Rectangle(Point.Empty,panelHover.Size));
						labelHover.DrawToBitmap(bitmap,labelHover.Bounds);//in a window that isn't shown the panel paints itself alone
						bitmap.Save(Path.Combine(folder,"finding-"+(int)(scale*100)+".png"),ImageFormat.Png);
					}
				});
			}
		}
		#endregion At any scale of the monitor

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetKeyboardState(byte[] arrayKeys);

		[DllImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool SetKeyboardState(byte[] arrayKeys);
	}
}
