// The Imaging module for the actions of the Images area: one image or mount on a display, or the whole module, neither of them shown; and the rows they begin with.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesModule {
		#region On the screen
		///<summary>The image or mount on a display, at its full size.</summary>
		public static void InDisplay(TrialContext trialContext,EnumImageNodeType nodeType,long key,Action<ControlImageDisplay> action) {
			Patient patient=GetPatient(trialContext);
			using Form form=new Form { Size=new Size(700,600) };
			using ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=patient,PatFolder=GetFolder(patient),Size=new Size(600,500) };
			form.Controls.Add(controlImageDisplay);
			_=form.Handle;
			controlImageDisplay.CreateControl();
			NodeTypeAndKey nodeTypeAndKey=new NodeTypeAndKey(nodeType,key);
			if(ControlImageDisplay.IsReadThroughApi && (nodeType==EnumImageNodeType.Document || nodeType==EnumImageNodeType.Mount)) {
				AskAsTheModule(controlImageDisplay,nodeTypeAndKey);
			}
			else if(nodeType==EnumImageNodeType.Document) {
				controlImageDisplay.SetDocumentShowing(0,Documents.GetByNum(key));
			}
			controlImageDisplay.SelectTreeNode2(nodeTypeAndKey);
			WaitForPictures(controlImageDisplay);
			ShowDrawings(controlImageDisplay);
			controlImageDisplay.ZoomSliderValue=100;
			action(controlImageDisplay);
			Settle();
		}

		///<summary>With the reads on, a display shows nothing that it did not ask for: SelectTreeNode2 then returns at once, and what is drawn on it afterwards is drawn on nothing.</summary>
		private static void AskAsTheModule(ControlImageDisplay controlImageDisplay,NodeTypeAndKey nodeTypeAndKey) {
			bool isThere=false;
			string textGone="";
			controlImageDisplay.EventViewGone+=(sender,text) => textGone=text;
			controlImageDisplay.AskView(nodeTypeAndKey,0);//no list here, so no category of it
			controlImageDisplay.WhenViewCurrent(() => isThere=true);
			WindowParts.WaitForReads(() => isThere || textGone!="");
			if(!isThere || !controlImageDisplay.SetShownFromView()) {
				throw new InvalidOperationException("The image is not shown: "+(textGone=="" ? "no answer" : textGone));
			}
		}

		///<summary>The pictures come in the background, and until the last one is there the program keeps every button off that works on them (SPEED step 3). An action calls the buttons
		///itself, so it waits as staff do.</summary>
		private static void WaitForPictures(ControlImageDisplay controlImageDisplay) {
			WindowParts.WaitForReads();//what is known of the picture comes before the picture
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(60);
			while(controlImageDisplay.IsLoadingPictures) {
				if(DateTime.Now>dateTimeEnd) {
					throw new TimeoutException("The pictures did not come within a minute.");
				}
				Application.DoEvents();
				System.Threading.Thread.Sleep(5);
			}
		}

		///<summary>As the module shows them at the start: what staff drew, and every layer of the analysis when its program link is on.</summary>
		public static void ShowDrawings(ControlImageDisplay controlImageDisplay,bool showOwn=true,bool showFindings=true) {
			controlImageDisplay.SetShowDrawings(showOwn,showFindings,Enum.GetValues(typeof(OpenPmsDentalBusiness.Pearl.EnumCategoryOD)).Cast<OpenPmsDentalBusiness.Pearl.EnumCategoryOD>().ToList());
		}

		///<summary>With the analysis's program link on, in this process only: its findings show on an image. No row changes.</summary>
		public static void WithAnalysisOn(Action action) {
			DataTable table=Programs.GetTableFromCache(false);
			DataTable tableOn=table.Copy();
			tableOn.Rows.Cast<DataRow>().Single(x => x["ProgName"].ToString()==ProgramName.Pearl.ToString())["Enabled"]="1";
			Programs.FillCacheFromTable(tableOn);
			try {
				action();
			}
			finally {
				Programs.FillCacheFromTable(table);
			}
		}

		public static void InDocument(TrialContext trialContext,Action<ControlImageDisplay> action) {
			InDisplay(trialContext,EnumImageNodeType.Document,trialContext.Keys["document"],action);
		}

		public static void InMount(TrialContext trialContext,Action<ControlImageDisplay> action) {
			InDisplay(trialContext,EnumImageNodeType.Mount,trialContext.Keys["mount"],action);
		}

		///<summary>The module itself with the patient, and the image or mount selected in its list. It lives shortly: its timers send images that wait on this computer.</summary>
		public static void InModule(TrialContext trialContext,EnumImageNodeType nodeType,long key,Action<ControlImages> action) {
			using Form form=new Form { Size=new Size(1200,900) };
			using ControlImages controlImages=new ControlImages { Size=new Size(1150,850) };
			form.Controls.Add(controlImages);
			_=form.Handle;
			controlImages.InitializeOnStartup();
			controlImages.ModuleSelected(trialContext.Keys["patient"]);
			WindowParts.WaitForReads();
			if(nodeType!=EnumImageNodeType.None) {
				Select(controlImages,new NodeTypeAndKey(nodeType,key));
			}
			action(controlImages);
			Settle();
			controlImages.ModuleUnselected();
		}

		///<summary>Chosen in the list, and shown: with the reads on it is there only once its answer is.</summary>
		public static void Select(ControlImages controlImages,NodeTypeAndKey nodeTypeAndKey) {
			controlImages.SelectTreeNode1(nodeTypeAndKey);
			if(!ControlImageDisplay.IsReadThroughApi) {
				return;
			}
			MethodInfo methodInfo=typeof(ControlImages).GetMethod("WhenSelected",BindingFlags.Instance|BindingFlags.NonPublic)
				??throw new MissingMethodException(nameof(ControlImages),"WhenSelected");
			bool isThere=false;
			methodInfo.Invoke(controlImages,new object[] { (Action)(() => isThere=true) });
			WindowParts.WaitForReads(() => isThere);
		}

		public static void InModuleMount(TrialContext trialContext,Action<ControlImages> action) {
			InModule(trialContext,EnumImageNodeType.Mount,trialContext.Keys["mount"],action);
		}

		///<summary>The display that the module has selected.</summary>
		public static ControlImageDisplay GetDisplay(ControlImages controlImages) {
			MethodInfo methodInfo=typeof(ControlImages).GetMethod("GetControlImageDisplaySelected",BindingFlags.Instance|BindingFlags.NonPublic)
				??throw new MissingMethodException(nameof(ControlImages),"GetControlImageDisplaySelected");
			return Invoke<ControlImageDisplay>(methodInfo,controlImages)??throw new InvalidOperationException("The module shows nothing.");
		}

		private static T Invoke<T>(MethodInfo methodInfo,object target,params object[] arrayArgs) {
			try {
				return (T)methodInfo.Invoke(target,arrayArgs)!;
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				throw;
			}
		}

		///<summary>What is still being saved: drawings, and what nobody waits for.</summary>
		public static void Settle() {
			DrawingSaves.Settle();
			ImagesCalls.Background.WaitForClosing(TimeSpan.FromMinutes(1));
		}

		///<summary>The mouse at a point of the image or mount, whatever its place on the display.</summary>
		public static void Mouse(ControlImageDisplay controlImageDisplay,string method,float x,float y) {
			MethodInfo methodInfo=typeof(ControlImageDisplay).GetMethod("ControlPointToBitmapPointF",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)
				??throw new MissingMethodException(nameof(ControlImageDisplay),"ControlPointToBitmapPointF");
			PointF point0=Invoke<PointF>(methodInfo,controlImageDisplay,new Point(0,0));
			PointF point1=Invoke<PointF>(methodInfo,controlImageDisplay,new Point(100,100));
			int xPanel=(int)Math.Round((x-point0.X)*100/(point1.X-point0.X));
			int yPanel=(int)Math.Round((y-point0.Y)*100/(point1.Y-point0.Y));
			Press(controlImageDisplay,"panelMain_"+method,null,new MouseEventArgs(MouseButtons.Left,1,xPanel,yPanel,0));
		}

		///<summary>Down at the first point, over the others, and up at the last.</summary>
		public static void Drag(ControlImageDisplay controlImageDisplay,params PointF[] arrayPoints) {
			Mouse(controlImageDisplay,"MouseDown",arrayPoints[0].X,arrayPoints[0].Y);
			foreach(PointF pointF in arrayPoints.Skip(1)) {
				Mouse(controlImageDisplay,"MouseMove",pointF.X,pointF.Y);
			}
			Mouse(controlImageDisplay,"MouseUp",arrayPoints[^1].X,arrayPoints[^1].Y);
		}
		#endregion On the screen

		#region The rows they begin with
		public static Patient GetPatient(TrialContext trialContext) {
			return Patients.GetPat(trialContext.Keys["patient"]);
		}

		public static string GetFolder(Patient patient) {
			return ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
		}

		public static Document GetDocument(TrialContext trialContext,string key="document") {
			return Documents.GetByNum(trialContext.Keys[key]);
		}

		///<summary>Two patients, who have their image folders.</summary>
		public static void ArrangePatients(TrialContext trialContext) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			Patient patientOther=Rows.NewPatient(fName:"Kim");
			trialContext.Keys["other"]=patientOther.PatNum;
			GetFolder(patient);
			GetFolder(patientOther);
		}

		///<summary>A picture of the patient, taken yesterday at nine.</summary>
		public static long AddPicture(TrialContext trialContext,string description="First",int shade=0,long mountItemNum=0,string toothNumbers="8",ImageType imageType=ImageType.Photo) {
			Document document=ImageStore.Import(ImagesFiles.PictureBytes(shade:shade),ImagesActions.CATEGORY,imageType,GetPatient(trialContext),"image/png",".png");
			Change(document,x => {
				x.Description=description;
				x.DateCreated=DateTime.Today.AddDays(-1).AddHours(9);
				x.ToothNumbers=toothNumbers;
				x.MountItemNum=mountItemNum;
			});
			return document.DocNum;
		}

		///<summary>Somebody else's change of an image, or one of the arrangement.</summary>
		public static void Change(Document document,Action<Document> action) {
			Document documentOld=document.Copy();
			action(document);
			Documents.Update(document,documentOld);
		}

		///<summary>Somebody else's change after the window read the image, in a later second: the program sees it by the row's time of change, which has whole seconds.</summary>
		public static void ChangeLater(Document document,Action<Document> action) {
			System.Threading.Thread.Sleep(1100);
			Change(document,action);
		}

		public static void ArrangePicture(TrialContext trialContext) {
			ArrangePatients(trialContext);
			trialContext.Keys["document"]=AddPicture(trialContext);
		}

		///<summary>A mount from yesterday with two slots, the second on the right and smaller.</summary>
		public static void ArrangeEmptyMount(TrialContext trialContext) {
			ArrangePatients(trialContext);
			Mount mount=new Mount { PatNum=trialContext.Keys["patient"],DocCategory=ImagesActions.CATEGORY,DateCreated=DateTime.Today.AddDays(-1).AddHours(8),Description="Two views",Note="",
				Width=320,Height=200,ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			trialContext.Keys["mount"]=mount.MountNum;
			trialContext.Keys["slot1"]=AddSlot(mount.MountNum,1,10,20,160,160,"8");
			trialContext.Keys["slot2"]=AddSlot(mount.MountNum,2,200,30,100,130,"19");
		}

		private static long AddSlot(long mountNum,int itemOrder,int x,int y,int width,int height,string toothNumbers) {
			return MountItems.Insert(new MountItem { MountNum=mountNum,ItemOrder=itemOrder,Xpos=x,Ypos=y,Width=width,Height=height,ToothNumbers=toothNumbers,TextShowing="" });
		}

		///<summary>With a picture in the first slot.</summary>
		public static void ArrangeMount(TrialContext trialContext) {
			ArrangeEmptyMount(trialContext);
			trialContext.Keys["document"]=AddPicture(trialContext,"",mountItemNum:trialContext.Keys["slot1"],imageType:ImageType.Radiograph);
		}

		///<summary>With a picture in each slot.</summary>
		public static void ArrangeFullMount(TrialContext trialContext) {
			ArrangeMount(trialContext);
			trialContext.Keys["document2"]=AddPicture(trialContext,"",40,trialContext.Keys["slot2"],"19",ImageType.Radiograph);
		}

		///<summary>With a picture in the first slot, and one beside the slots, taken out before.</summary>
		public static void ArrangeUnmounted(TrialContext trialContext) {
			ArrangeMount(trialContext);
			trialContext.Keys["unmounted"]=AddSlot(trialContext.Keys["mount"],-1,0,0,100,130,"19");
			trialContext.Keys["document2"]=AddPicture(trialContext,"Taken out",40,trialContext.Keys["unmounted"],"19",ImageType.Radiograph);
		}

		///<summary>A mount and a picture that is in none.</summary>
		public static void ArrangeMountAndPicture(TrialContext trialContext) {
			ArrangeMount(trialContext);
			trialContext.Keys["single"]=AddPicture(trialContext,"Single",80,toothNumbers:"3",imageType:ImageType.Radiograph);
		}

		///<summary>A line of the analysis service on the image, as its answer left it.</summary>
		public static long AddFinding(long docNum) {
			ImageDraw imageDraw=new ImageDraw { DocNum=docNum,ColorDraw=Color.Yellow,ColorBack=Color.Transparent,DrawType=ImageDrawType.Line,ImageAnnotVendor=EnumImageAnnotVendor.Pearl };
			imageDraw.SetDrawingSegment(new List<PointF> { new PointF(20,20),new PointF(60,40) });
			return ImageDraws.Insert(imageDraw);
		}

		///<summary>A text of the analysis service, whose words have a semicolon.</summary>
		public static long AddFindingText(long docNum) {
			ImageDraw imageDraw=new ImageDraw { DocNum=docNum,ColorDraw=Color.Yellow,ColorBack=Color.Black,DrawType=ImageDrawType.Text,FontSize=12,ImageAnnotVendor=EnumImageAnnotVendor.Pearl };
			imageDraw.SetLocAndText(new Point(60,60),"3.2mm; mesial");
			return ImageDraws.Insert(imageDraw);
		}

		///<summary>A line that staff drew, on an image or on a mount.</summary>
		public static long AddLine(long docNum,long mountNum=0) {
			ImageDraw imageDraw=new ImageDraw { DocNum=docNum,MountNum=mountNum,ColorDraw=Color.Red,ColorBack=Color.Transparent,DrawType=ImageDrawType.Line };
			imageDraw.SetDrawingSegment(new List<PointF> { new PointF(100,100),new PointF(150,120) });
			return ImageDraws.Insert(imageDraw);
		}

		///<summary>A sheet from yesterday that shows the image, which therefore cannot be deleted or moved.</summary>
		public static void ShowInSheet(TrialContext trialContext,long docNum) {
			SheetFields.Insert(new SheetField { SheetNum=ImagesWindows.NewSheet(trialContext.Keys["patient"],SheetTypeEnum.PatientLetter,description:"Letter with a picture"),
				FieldType=SheetFieldType.PatImage,FieldName="0",FieldValue=POut.Long(docNum),FontName="",RadioButtonGroup="",RadioButtonValue="",ReportableName="",UiLabelMobile="",
				UiLabelMobileRadioButton="" });
		}

		///<summary>A file of another program in the patient's own folder.</summary>
		public static void PutIntoFolder(TrialContext trialContext,string pathSource) {
			File.Copy(pathSource,Path.Combine(GetFolder(GetPatient(trialContext)),Path.GetFileName(pathSource)));
		}
		#endregion The rows they begin with
	}
}
