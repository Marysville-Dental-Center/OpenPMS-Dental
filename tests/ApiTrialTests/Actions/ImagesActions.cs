// The Images area: the documents of a patient's images: how they come in, their details, signature, turns, crop and filters, and how they go (docs/specs/api-images-forms.md, sections 3
// and 4; port note MA-ROUTE-IMAGES).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.ImagesModule;
using static ApiTrialTests.Actions.ImagesWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesActions {
		///<summary>Patient Treatment, one of the image categories of the start.</summary>
		public const long CATEGORY=133;
		private const long CATEGORY_OTHER=135;
		private const EnumPermType CREATE=EnumPermType.ImageCreate;
		private const EnumPermType EDIT=EnumPermType.ImageEdit;
		private const EnumPermType DELETE=EnumPermType.ImageDelete;

		public static readonly TrialAction[] Actions=new[] {
			#region New
			new TrialAction("Two pictures are dragged in from a folder",ArrangePatients,x => {
				DragDropImportEventArgs dragDropImportEventArgs=new DragDropImportEventArgs { DefNumNew=CATEGORY,
					ListFileNames=new List<string> { Dated(ImagesFiles.Picture(x)),Dated(ImagesFiles.Picture(x,"tooth.jpg",shade:40)) } };
				InModule(x,EnumImageNodeType.None,0,controlImages => Press(controlImages,"imageSelector_DragDropImport",null,dragDropImportEventArgs));
			}) { Permission=CREATE },
			new TrialAction("A PDF is imported",ArrangePatients,x => Import(x,ImagesFiles.Pdf(x))) { Permission=CREATE },
			new TrialAction("A text without an ending is imported",ArrangePatients,x => {
				string path=Path.Combine(x.Folder,"notes");
				File.WriteAllText(path,"Seen by the other office.");
				Import(x,path);
			}) { Permission=CREATE },
			new TrialAction("A file is imported whose name the patient has already",ArrangePicture,x => {
				string path=ImagesFiles.Picture(x,Path.GetFileName(GetDocument(x).FileName),shade:40);
				Document document=ImageStore.Import(Dated(path),CATEGORY,GetPatient(x),doAvoidOverwrite:true);
				x.SayKey("New","document",document.DocNum);
			}) { Permission=CREATE },
			new TrialAction("An X-ray film is scanned",ArrangePatients,x => {
				using Bitmap bitmap=ImagesFiles.Draw();
				x.SayKey("New","document",ImageStore.Import(bitmap,CATEGORY,ImageType.Radiograph,GetPatient(x),doPrintHeading:true).DocNum);
			}) { Permission=CREATE },
			new TrialAction("A page is scanned",ArrangePatients,x => {
				using Bitmap bitmap=ImagesFiles.Draw(850,1100);
				x.SayKey("New","document",ImageStore.Import(bitmap,CATEGORY_OTHER,ImageType.Document,GetPatient(x)).DocNum);
			}) { Permission=CREATE },
			new TrialAction("A form is taken from the Forms folder",ArrangePatients,x => {
				string folder=Path.Combine(ImageStore.GetPreferredAtoZpath(),"Forms");
				string path=Path.Combine(folder,"trial-consent.pdf");
				Directory.CreateDirectory(folder);
				File.WriteAllBytes(path,ImagesFiles.PdfBytes());
				try {
					x.SayKey("New","document",ImageStore.ImportForm(Path.GetFileName(path),CATEGORY,GetPatient(x)).DocNum);
				}
				finally {
					File.Delete(path);
				}
			}) { Permission=CREATE },
			new TrialAction("A copy of a letter is kept, named after its number",ArrangePatients,x => {
				Document document=ImageStore.ImportArchive(ImagesFiles.Pdf(x),CATEGORY_OTHER,GetPatient(x),docNum => "Letter to the school "+docNum);
				x.Say("Description",document.Description.Replace(document.DocNum.ToString(),"(its number)"));
			}) { Permission=CREATE },
			new TrialAction("The module finds a file that another program put into the folder",x => {
				ArrangePicture(x);
				PutIntoFolder(x,Dated(ImagesFiles.Picture(x,"from-camera.png",shade:40)));
			},x => InModule(x,EnumImageNodeType.Document,x.Keys["document"],controlImages => { })) { Permission=EnumPermType.ImagingModule },
			new TrialAction("A picture is copied and pasted beside the first",ArrangeDrawnPicture,x => {
				OnFrm(x,nameof(FrmDocInfo),frm => {
					Type(frm,"textDescript","Copy for the letter");
					Press(frm,"butSave_Click");
				});
				InDocument(x,display => display.ToolBarPasteTypeAndKey(new NodeTypeAndKey(EnumImageNodeType.Document,x.Keys["document"])));
			}) { Permission=CREATE },
			new TrialAction("A picture is pasted without its drawings",ArrangeDrawnPicture,x => {
				OnFrm(x,nameof(FrmDocInfo),frm => Press(frm,"butSave_Click"));
				InDocument(x,display => display.ToolBarPasteTypeAndKey(new NodeTypeAndKey(EnumImageNodeType.Document,x.Keys["document"]) { IsWithoutDrawings=true }));
			}) { Permission=CREATE },
			new TrialAction("A pasted picture is given up",ArrangePicture,x =>
				InDocument(x,display => display.ToolBarPasteTypeAndKey(new NodeTypeAndKey(EnumImageNodeType.Document,x.Keys["document"])))) { Permission=CREATE },
			new TrialAction("A picture is pasted into another patient's images",ArrangeDrawnPicture,x => {
				Document document=ImageTransfer.CopyDocument(GetDocument(x),GetPatient(x),Patients.GetPat(x.Keys["other"]),CATEGORY_OTHER,null,doCopyDrawings:true,text => x.Say("Warning",text));
				x.SayKey("New","document",document.DocNum);
			}) { Permission=CREATE },
			#endregion New

			#region Details
			new TrialAction("The details of a picture are changed",ArrangePicture,x => InInfo(x,frm => {
				Type(frm,"textDescript","Before the filling");
				Type(frm,"textDate",DateTime.Today.AddDays(-2).ToShortDateString());
				Type(frm,"textTime","2:30:00 PM");
				Type(frm,"textToothNumbers","3-5");
				Get<WpfControls.UI.ListBox>(frm,"listType").SelectedIndex=(int)ImageType.Radiograph;
				Get<WpfControls.UI.CheckBox>(frm,"checkPrintHeading").Checked=true;
				SelectCategory(frm,CATEGORY_OTHER);
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The details of a picture are saved as they are",ArrangePicture,x => InInfo(x,frm => Press(frm,"butSave_Click"))) { Permission=EDIT,DaysAgo=1,ChangesNothing="nothing was changed in the window" },
			new TrialAction("A picture gets a later date",ArrangePicture,LaterDate) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator,
				ChangeBack=x => Change(GetDocument(x),document => document.DateCreated=DateTime.Today.AddDays(-1).AddHours(9)) },
			new TrialAction("A picture gets a later date from somebody who may not",ArrangePicture,LaterDate) { Permission=EDIT,DaysAgo=1,ChangesNothing="a later date asks for the permission to delete" },
			new TrialAction("The teeth of a picture are not teeth",ArrangePicture,x => InInfo(x,frm => {
				Type(frm,"textToothNumbers","40");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1,ChangesNothing="the window refuses them" },
			new TrialAction("The details of a picture in a category that is hidden now are changed",x => {
				ArrangePicture(x);
				long defNum=DefT.CreateDefinition(DefCat.ImageCats,"Old pictures",isHidden:true).DefNum;
				Change(GetDocument(x),document => document.DocCategory=defNum);
				Defs.RefreshCache();
			},x => {
				Defs.RefreshCache();
				InInfo(x,frm => {
					Type(frm,"textDescript","Second");
					Press(frm,"butSave_Click");
				});
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The description of an old picture is changed",ArrangeOld,x => InInfo(x,frm => {
				Type(frm,"textDescript",(GetDocument(x).Description??"")+" again");//a row can have two names, and is changed under both
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,KindsOf="document",RowsLeftOut={ [7002304L]="its patient is gone, and the window belongs to a patient" } },
			new TrialAction("A picture is described that somebody else described meanwhile",ArrangePicture,x => InSeenInfo(x,frm => {
				Type(frm,"textDescript","Mine");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1,Read=x => x.Kept["document"]=GetDocument(x),Between=x => ChangeLater(GetDocument(x),document => document.Description="Theirs") },
			new TrialAction("A picture is described whose teeth somebody else changed meanwhile",ArrangePicture,x => InSeenInfo(x,frm => {
				Type(frm,"textDescript","Mine");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1,Read=x => x.Kept["document"]=GetDocument(x),Between=x => ChangeLater(GetDocument(x),document => document.ToothNumbers="19") },
			new TrialAction("A picture is described that somebody else deleted meanwhile",ArrangePicture,x => InSeenInfo(x,frm => {
				Type(frm,"textDescript","Mine");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1,Read=x => x.Kept["document"]=GetDocument(x),Between=x => DeletePicture(x) },
			new TrialAction("A picture is dragged to another category",ArrangePicture,x => InModule(x,EnumImageNodeType.Document,x.Keys["document"],controlImages =>
				Press(controlImages,"imageSelector_DraggedToCategory",null,new DragEventArgsOD { DocNum=x.Keys["document"],DefNumNew=CATEGORY_OTHER }))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The teeth of a picture are picked",ArrangePicture,x => {
				x.Windows[nameof(FormToothPicker)]=form => {
					Type(form,"textTeeth","9,10");
					Press(form,"butOK_Click");
				};
				InDocument(x,display => display.EditTeeth(0));
			}) { Permission=EDIT,DaysAgo=1 },
			#endregion Details

			#region Note and signature
			new TrialAction("A picture is signed",ArrangePicture,x => InSign(x,frm => {
				Type(frm,"textNote","Seen with the parents\r\nand explained");
				Sign(GetSignatureBox(frm));
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.ImageSignatureCreate },
			new TrialAction("A note is written without a signature",ArrangePicture,x => InSign(x,frm => {
				Type(frm,"textNote","To be asked about");
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.ImageSignatureCreate },
			new TrialAction("The signature of a picture is cleared",ArrangeSigned,x => InSign(x,frm => {
				GetSignatureBox(frm).ClearSignature();
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.SignedImageEdit,DaysAgo=1 },
			new TrialAction("The note under a signature is changed, and it is signed again",ArrangeSigned,x => InSign(x,frm => {
				Type(frm,"textNote","Seen with both parents");
				Sign(GetSignatureBox(frm));
				Press(frm,"butSave_Click");
			})) { Permission=EnumPermType.SignedImageEdit,DaysAgo=1 },
			new TrialAction("A signed picture is described",ArrangeSigned,x => {
				InInfo(x,frm => {
					Type(frm,"textDescript","Signed one");
					Press(frm,"butSave_Click");
				});
				SaySignature(x);
			}) { Permission=EnumPermType.SignedImageEdit,DaysAgo=1 },
			new TrialAction("A picture is signed whose note somebody else changed meanwhile",ArrangePicture,x => {
				OnFrm(x,nameof(FrmDocSign),frm => {
					Type(frm,"textNote","My note");
					Sign(GetSignatureBox(frm));
					Press(frm,"butSave_Click");
				});
				x.Say("Saved",new FrmDocSign((Document)x.Kept["document"],GetPatient(x)).ShowDialog());
				x.Say("The note",GetDocument(x).Note);
			}) { Permission=EnumPermType.ImageSignatureCreate,Read=x => x.Kept["document"]=GetDocument(x),Between=x => ChangeLater(GetDocument(x),document => document.Note="Their note") },
			new TrialAction("A picture that an interface left in a note is opened",x => {
				ArrangePicture(x);
				Change(GetDocument(x),document => document.Note="_rawBase64_:.png_"+Convert.ToBase64String(ImagesFiles.PictureBytes(60,40)));
			},x => InDocument(x,display => { })) { Permission=EnumPermType.ImagingModule },
			new TrialAction("A picture whose address an interface left in a note is opened",x => {
				ArrangePicture(x);
				string path=Path.Combine(AppContext.BaseDirectory,"note-picture.png");//one file for both sides, so that both notes say the same; it goes with the run's copy
				if(!File.Exists(path)) {
					try {
						File.WriteAllBytes(path,ImagesFiles.PictureBytes(60,40));
					}
					catch(IOException) when(File.Exists(path)) {
						//the other side writes it at this moment
					}
				}
				Change(GetDocument(x),document => document.Note="_download_:"+new Uri(path).AbsoluteUri);
			},x => InDocument(x,display => { })) { Permission=EnumPermType.ImagingModule },
			#endregion Note and signature

			#region The picture
			new TrialAction("A picture is flipped",ArrangePicture,x => InDocument(x,display => display.ToolBarFlip_Click())) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture on its side is flipped",x => {
				ArrangePicture(x);
				Change(GetDocument(x),document => document.DegreesRotated=90);
			},x => InDocument(x,display => display.ToolBarFlip_Click())) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is turned to the left",ArrangePicture,x => InDocument(x,display => display.ToolBarRotateL_Click())) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is turned to the right",ArrangePicture,x => InDocument(x,display => display.ToolBarRotateR_Click())) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is turned upside down",ArrangePicture,x => InDocument(x,display => display.ToolBarRotate180_Click())) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A signed picture is turned to the right",ArrangeSigned,x => {
				InDocument(x,display => display.ToolBarRotateR_Click());
				SaySignature(x);
			}) { Permission=EnumPermType.SignedImageEdit,DaysAgo=1 },
			new TrialAction("The size window turns a picture a little",ArrangePicture,x => {
				OnFrm(x,nameof(FrmDocumentSize),frm => {
					Type(frm,"textDegreesRotated","12.5");
					Get<WpfControls.UI.CheckBox>(frm,"checkIsFlipped").Checked=true;
					Press(frm,"butSave_Click");
				});
				InDocument(x,display => display.ToolBarSize_Click());
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The size window puts everything back",x => {
				ArrangePicture(x);
				Change(GetDocument(x),document => {
					document.IsFlipped=true;
					document.DegreesRotated=90;
					document.CropX=10;
					document.CropY=-5;
					document.CropW=100;
					document.CropH=80;
				});
			},x => {
				OnFrm(x,nameof(FrmDocumentSize),frm => {
					Press(frm,"butResetAll_Click");//saves and closes the window
				});
				InDocument(x,display => display.ToolBarSize_Click());
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is cropped",ArrangePicture,x => InDocument(x,display => {
				display.SetCropPanAdj(EnumCropPanAdj.Crop);
				Drag(display,new PointF(40,30),new PointF(100,80),new PointF(200,150));
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The brightness of a picture is set with the slider",ArrangePicture,x => InDocument(x,display => {
				Document document=display.GetDocumentShowing(0);
				document.WindowingMin=30;
				document.WindowingMax=200;
				display.SaveWindowFromSlider();
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The slider is let go where it was",ArrangePicture,x => {
				InDocument(x,display => display.SaveWindowFromSlider());
				x.Say("The brightness",GetDocument(x).WindowingMin+" to "+GetDocument(x).WindowingMax);
			}) { Permission=EDIT,DaysAgo=1,ChangesNothing="the brightness is the same" },
			new TrialAction("A picture is sharpened, and its brightness set",ArrangePicture,x => Enhance(x,new ImageAdjustSettings(),
				new ImageAdjustSettings { Gamma=1.25,Sharpen=40,IsAutoContrast=true },window:(20,220))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The filters of a picture are taken off",x => {
				ArrangePicture(x);
				DocumentAdjusts.Upsert(DocumentAdjust.FromSettings(x.Keys["document"],new ImageAdjustSettings { Sharpen=40,IsInverted=true }));
			},x => Enhance(x,new ImageAdjustSettings { Sharpen=40,IsInverted=true },new ImageAdjustSettings(),null)) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture that an old version cropped is opened",x => {
				ArrangePicture(x);
				Change(GetDocument(x),document => {
					document.IsCropOld=true;
					document.CropX=20;
					document.CropY=10;
					document.CropW=120;
					document.CropH=90;
				});
			},x => InDocument(x,display => { })) { Permission=EnumPermType.ImagingModule },
			new TrialAction("A video is trimmed at both ends",ArrangeVideo,x => InVideo(x,controlVideoPlayer => Press(controlVideoPlayer,"SetTrim",1000,5000)))
				{ Permission=EDIT,DaysAgo=1 },
			new TrialAction("A video is trimmed at its start",ArrangeVideo,x => InVideo(x,controlVideoPlayer => Press(controlVideoPlayer,"SetTrim",2000,null))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The trim of a video is taken off",x => {
				ArrangeVideo(x);
				DocumentAdjust documentAdjust=DocumentAdjust.FromSettings(x.Keys["document"],new ImageAdjustSettings());
				documentAdjust.TrimStartMs=1000;
				documentAdjust.TrimEndMs=5000;
				DocumentAdjusts.Upsert(documentAdjust);
			},x => InVideo(x,controlVideoPlayer => Press(controlVideoPlayer,"SetTrim",0,0))) { Permission=EDIT,DaysAgo=1 },
			#endregion The picture

			#region Away
			new TrialAction("A picture is deleted with its drawings",ArrangeDrawnPicture,DeleteInModule) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			new TrialAction("A signed picture is deleted",ArrangeSigned,DeleteInModule) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			new TrialAction("A picture is deleted by somebody who may not",ArrangePicture,DeleteInModule) { Permission=EnumPermType.ImagingModule },
			new TrialAction("A picture that a sheet shows is not deleted",x => {
				ArrangePicture(x);
				ShowInSheet(x,x.Keys["document"]);
			},DeleteInModule) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			new TrialAction("A picture that is attached to a task is not deleted",x => {
				ArrangePicture(x);
				AttachToTask(x);
			},DeleteInModule) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			new TrialAction("An old picture is deleted",ArrangeOld,x => {
				if(Documents.GetByNum(x.Keys["document"],doReturnNullIfNotFound:true)==null) {
					x.Say("Not possible","it was deleted under another of its names");
					return;
				}
				ImageStore.DeleteDocuments(new[] { GetDocument(x) },GetFolder(GetPatient(x)));
			})
				{ KindsOf="document",User=TrialUser.Administrator,RowsLeftOut={ [7002304L]="its patient is gone, and with the patient the name of the folder" },Permission=EnumPermType.ImageDelete },
			new TrialAction("A picture is moved to another patient",ArrangeDrawnPicture,Move) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			new TrialAction("A picture that a sheet shows is not moved",x => {
				ArrangePicture(x);
				ShowInSheet(x,x.Keys["document"]);
			},Move) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator,ChangesNothing="the sheet would lose it" },
			new TrialAction("A picture is moved that somebody else turned meanwhile",ArrangePicture,x => SayMoved(x,ImageTransfer.Move(new List<Document> { (Document)x.Kept["document"] },null,
				GetPatient(x),Patients.GetPat(x.Keys["other"])))) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator,Read=x => x.Kept["document"]=GetDocument(x),
				Between=x => ChangeLater(GetDocument(x),document => document.DegreesRotated=90),ChangesNothing="the program sees the other's change and moves none" },
			#endregion Away
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people describe one picture",ArrangePicture,x => Describe(x,"One"),x => Describe(x,"Two"),x => {
				x.Say("Described",new[] { "One","Two" }.Contains(GetDocument(x).Description));
				x.Say("Pictures",Documents.GetAllWithPat(x.Keys["patient"]).Count());
				Rows.SayLines(x);
			}) { Permission=EnumPermType.ImagingModule },
			new TrialRace("One describes a picture while another turns it",ArrangePicture,x => Describe(x,"One"),x => InDocument(x,display => display.ToolBarRotateR_Click()),x => {
				Document document=GetDocument(x);
				x.Say("Description",document.Description);
				x.Say("Turned",document.DegreesRotated);
				Rows.SayLines(x);
			}) { Permission=EnumPermType.ImagingModule },
			new TrialRace("One deletes a picture while another moves it to another patient",ArrangePicture,DeletePicture,Move,x =>
				x.Say("Pictures left at the first patient",Documents.GetAllWithPat(x.Keys["patient"]).Count())) { User=TrialUser.Administrator,Permission=EnumPermType.ImageDelete },
		};

		#region How they begin
		private static void ArrangeDrawnPicture(TrialContext trialContext) {
			ArrangePicture(trialContext);
			AddLine(trialContext.Keys["document"]);
			AddFinding(trialContext.Keys["document"]);
			DocumentAdjusts.Upsert(DocumentAdjust.FromSettings(trialContext.Keys["document"],new ImageAdjustSettings { Sharpen=20 }));
		}

		private static void ArrangeSigned(TrialContext trialContext) {
			ArrangePicture(trialContext);
			Document document=GetDocument(trialContext);
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.Document };
			Sign(signatureBoxWrapper);
			Change(document,x => {
				x.Note="Seen with the parents";
				x.Signature=signatureBoxWrapper.GetSignature(ImageStore.GetHashString(x,GetFolder(GetPatient(trialContext))));
			});
		}

		///<summary>The program shows it by its ending; nothing of this trial plays it.</summary>
		private static void ArrangeVideo(TrialContext trialContext) {
			ArrangePatients(trialContext);
			string path=Path.Combine(trialContext.Folder,"smile.mp4");
			File.WriteAllBytes(path,Enumerable.Range(0,4000).Select(x => (byte)(x*7%256)).ToArray());
			trialContext.Keys["document"]=ImageStore.Import(Dated(path),CATEGORY,GetPatient(trialContext)).DocNum;
		}

		private static void ArrangeOld(TrialContext trialContext) {
			trialContext.Keys["patient"]=GetDocument(trialContext).PatNum;
		}

		///<summary>An import takes the date of the file.</summary>
		private static string Dated(string path) {
			File.SetLastWriteTime(path,DateTime.Today.AddDays(-1).AddHours(9));
			return path;
		}

		private static void AttachToTask(TrialContext trialContext) {
			Task task=new Task { TaskListNum=0,Descript="Ask about the picture",KeyNum=trialContext.Keys["patient"],ObjectType=TaskObjectType.Patient,UserNum=Security.CurUser.UserNum,
				DateTimeEntry=DateTime.Today.AddDays(-1).AddHours(10),PriorityDefNum=0,DescriptOverride="",ReminderGroupId="" };
			long taskNum=Tasks.Insert(task);
			TaskAttachments.Insert(new TaskAttachment { TaskNum=taskNum,DocNum=trialContext.Keys["document"],Description="",TextValue="" });
		}
		#endregion How they begin

		#region What staff do
		private static void Import(TrialContext trialContext,string path) {
			trialContext.SayKey("New","document",ImageStore.Import(Dated(path),CATEGORY,GetPatient(trialContext)).DocNum);
		}

		///<summary>Info, from the picture on the screen.</summary>
		private static void InInfo(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmDocInfo),action);
			InDocument(trialContext,display => display.ToolBarInfo_Click(null,EventArgs.Empty));
		}

		///<summary>The same window with the picture as Read had it on the screen.</summary>
		private static void InSeenInfo(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmDocInfo),action);
			trialContext.Say("Saved",new FrmDocInfo(GetPatient(trialContext),(Document)trialContext.Kept["document"]).ShowDialog());
		}

		private static void LaterDate(TrialContext trialContext) {
			InInfo(trialContext,frm => {
				Type(frm,"textDate",DateTime.Today.ToShortDateString());
				Press(frm,"butSave_Click");
			});
		}

		private static void SelectCategory(object frm,long defNum) {
			Get<WpfControls.UI.ListBox>(frm,"listCategory").SelectedIndex=Defs.GetDefsForCategory(DefCat.ImageCats,true).FindIndex(x => x.DefNum==defNum);
		}

		private static void InSign(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmDocSign),action);
			InModule(trialContext,EnumImageNodeType.Document,trialContext.Keys["document"],controlImages => Press(controlImages,"ToolBarSign_Click"));
			SaySignature(trialContext);
		}

		private static SignatureBoxWrapper GetSignatureBox(object frm) {
			return Get<SignatureBoxWrapper>(frm,"signatureBoxWrapper");
		}

		///<summary>What staff would see when the note is opened again.</summary>
		private static void SaySignature(TrialContext trialContext) {
			Document document=GetDocument(trialContext);
			if(string.IsNullOrEmpty(document.Signature)) {
				trialContext.Say("The signature","none");
				return;
			}
			using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper { SignatureMode=SignatureBoxWrapper.SigMode.Document };
			signatureBoxWrapper.FillSignature(document.SigIsTopaz,ImageStore.GetHashString(document,GetFolder(GetPatient(trialContext))),document.Signature);
			trialContext.Say("The signature",signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank ? "valid" : "invalid");
		}

		///<summary>The Enhance window's save.</summary>
		private static void Enhance(TrialContext trialContext,ImageAdjustSettings settingsOld,ImageAdjustSettings settingsNew,(int min,int max)? window) {
			InDocument(trialContext,display => {
				Document document=display.GetDocumentShowing(0);
				Document documentOld=document.Copy();
				if(window!=null) {
					document.WindowingMin=window.Value.min;
					document.WindowingMax=window.Value.max;
				}
				trialContext.Say("Saved",display.SaveAdjust(document,documentOld,settingsOld,settingsNew,out bool isFailed));
				trialContext.Say("Failed",isFailed);
			});
		}

		///<summary>The player after it opened a video of ten seconds; the browser in it is not started.</summary>
		private static void InVideo(TrialContext trialContext,Action<ControlVideoPlayer> action) {
			using ControlVideoPlayer controlVideoPlayer=new ControlVideoPlayer(x => x);
			_=controlVideoPlayer.Handle;
			Set(controlVideoPlayer,"_document",GetDocument(trialContext));
			Set(controlVideoPlayer,"_patient",GetPatient(trialContext));
			Set(controlVideoPlayer,"_isOpened",true);
			Set(controlVideoPlayer,"_durationMs",10000);
			action(controlVideoPlayer);
			trialContext.Say("Plays",controlVideoPlayer.TrimStartMs+" to "+controlVideoPlayer.TrimEndMs);
			trialContext.Say("Under the video",controlVideoPlayer.MessageText);
		}

		private static void DeleteInModule(TrialContext trialContext) {
			InModule(trialContext,EnumImageNodeType.Document,trialContext.Keys["document"],controlImages => Press(controlImages,"ToolBarDelete_Click"));
		}

		private static void DeletePicture(TrialContext trialContext) {
			Document? document=FindPicture(trialContext);
			if(document!=null) {
				ImageStore.DeleteDocuments(new[] { document },GetFolder(GetPatient(trialContext)));
			}
		}

		///<summary>null when it is gone from the patient's images, as the list would show it.</summary>
		private static Document? FindPicture(TrialContext trialContext) {
			Document? document=Documents.GetByNum(trialContext.Keys["document"],doReturnNullIfNotFound:true);
			if(document==null || document.PatNum!=trialContext.Keys["patient"]) {
				trialContext.Say("The picture","gone");
				return null;
			}
			return document;
		}

		private static void Move(TrialContext trialContext) {
			Document? document=FindPicture(trialContext);
			if(document!=null) {
				SayMoved(trialContext,ImageTransfer.Move(new List<Document> { document },null,GetPatient(trialContext),Patients.GetPat(trialContext.Keys["other"])));
			}
		}

		public static void SayMoved(TrialContext trialContext,ImageTransfer.MoveResult moveResult) {
			trialContext.Say("Not moved because",moveResult.Error);
			trialContext.Say("Left to do",moveResult.Warning);
			trialContext.Say("Moved",moveResult.ListDocNums.Count);
		}

		private static void Describe(TrialContext trialContext,string description) {
			InInfo(trialContext,frm => {
				Type(frm,"textDescript",description);
				Press(frm,"butSave_Click");
			});
		}
		#endregion What staff do
	}
}
