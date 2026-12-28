// The Images area: mounts and what is in them: made, described, laid out, filled, emptied, split, grouped, copied, moved and deleted (docs/specs/api-images-forms.md, section 5; port note
// MA-ROUTE-IMAGES).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.Actions.ImagesModule;
using static ApiTrialTests.Actions.ImagesWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesMountsActions {
		private const long CATEGORY_OTHER=135;
		private const string LAYOUT="Two views of the trial";
		private const EnumPermType CREATE=EnumPermType.ImageCreate;
		private const EnumPermType EDIT=EnumPermType.ImageEdit;
		private const EnumPermType DELETE=EnumPermType.ImageDelete;

		public static readonly TrialAction[] Actions=new[] {
			#region The mount
			new TrialAction("A mount is made from its layout",ArrangeMountDef,x => {
				MountDefs.RefreshCache();
				OnFrm(x,nameof(FrmMountAndAcquire),frm => {
					object listViewMounts=Get<object>(frm,"listViewMounts");
					listViewMounts.GetType().GetProperty("SelectedIndex")!.SetValue(listViewMounts,MountDefs.GetDeepCopy().FindIndex(y => y.Description==LAYOUT));
					Press(frm,"butMount_Click");
				});
				InModule(x,EnumImageNodeType.None,0,controlImages => Press(controlImages,"ToolBarMountAcquire_Click"));
			}) { Permission=CREATE },
			new TrialAction("The mount of a camera session without a photo is taken away again",x => {
				ArrangeEmptyMount(x);
				Mount mount=GetMount(x);
				mount.DateCreated=DateTime.Today;//the session has just made it
				Mounts.Update(mount);
			},x =>
				InModule(x,EnumImageNodeType.None,0,controlImages => Press(controlImages,"RemoveEmptyCameraMount",x.Keys["mount"],x.Keys["patient"]))) { Permission=CREATE },
			new TrialAction("The mount of a camera session with a photo stays",ArrangeMount,x =>
				InModule(x,EnumImageNodeType.None,0,controlImages => {
					Press(controlImages,"RemoveEmptyCameraMount",x.Keys["mount"],x.Keys["patient"]);
					x.Say("The mount is there",Mounts.GetByNum(x.Keys["mount"]).MountNum!=0);
				})) { Permission=CREATE },
			new TrialAction("The details of a mount are changed, its pictures go to the new category",ArrangeFullMount,x => InInfo(x,frm => {
				Type(frm,"textDescription","Bitewings");
				Type(frm,"textNote","Taken before the filling");
				Type(frm,"textDate",DateTime.Today.AddDays(-2).ToShortDateString());
				Get<WpfControls.UI.ListBox>(frm,"listCategory").SelectedIndex=Defs.GetDefsForCategory(DefCat.ImageCats,true).FindIndex(y => y.DefNum==CATEGORY_OTHER);
				Get<WpfControls.UI.CheckBox>(frm,"checkFlipOnAcquire").Checked=true;
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The details of a mount are saved as they are",ArrangeMount,x => InInfo(x,frm => Press(frm,"butSave_Click"))) { Permission=EDIT,DaysAgo=1,ChangesNothing="nothing was changed in the window" },
			new TrialAction("An old mount is described",x => x.Keys["patient"]=Mounts.GetByNum(x.Keys["mount"]).PatNum,x => {
				OnFrm(x,nameof(FrmMountEdit),frm => {
					Type(frm,"textDescription","Seen again");
					SelectWhenNone(frm);
					Press(frm,"butSave_Click");
				});
				x.Say("Saved",new FrmMountEdit { MountCur=Mounts.GetByNum(x.Keys["mount"]) }.ShowDialog());
			}) { Permission=EDIT,KindsOf="mount" },
			new TrialAction("A mount is described that somebody else described meanwhile",ArrangeMount,x => {
				OnFrm(x,nameof(FrmMountEdit),frm => {
					Type(frm,"textDescription","Mine");
					Press(frm,"butSave_Click");
				});
				x.Say("Saved",new FrmMountEdit { MountCur=(Mount)x.Kept["mount"] }.ShowDialog());
			}) { Permission=EDIT,DaysAgo=1,Read=x => x.Kept["mount"]=GetMount(x),Between=x => {
				Mount mount=GetMount(x);
				Mount mountOld=mount.Copy();
				mount.Description="Theirs";
				Mounts.Update(mount,mountOld);
			} },
			new TrialAction("A mount is dragged to another category",ArrangeFullMount,x => InModuleMount(x,controlImages =>
				Press(controlImages,"imageSelector_DraggedToCategory",null,new DragEventArgsOD { MountNum=x.Keys["mount"],DefNumNew=CATEGORY_OTHER }))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A mount is deleted with its pictures and drawings",x => {
				ArrangeFullMount(x);
				AddLine(0,x.Keys["mount"]);
				AddFinding(x.Keys["document"]);
				x.Kept["mount"]=GetMount(x);
				x.Kept["slots"]=MountItems.GetItemsForMount(x.Keys["mount"]);
				x.Kept["pictures"]=GetMounted(x);
			},x => InModuleMount(x,controlImages => Press(controlImages,"ToolBarDelete_Click"))) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator,ChangeBack=PutMountBack },
			new TrialAction("An empty mount is deleted",ArrangeEmptyMount,x => InModuleMount(x,controlImages => Press(controlImages,"ToolBarDelete_Click"))) {
				Permission=EnumPermType.ImagingModule,OpenToAnybody=new[] { "deleteMount" } },
			new TrialAction("A mount with a picture that a sheet shows is not deleted",x => {
				ArrangeMount(x);
				ShowInSheet(x,x.Keys["document"]);
			},x => InModuleMount(x,controlImages => Press(controlImages,"ToolBarDelete_Click"))) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			#endregion The mount

			#region Its layout
			new TrialAction("A slot is added to the layout of a mount and moved into it",ArrangeMount,x => InLayout(x,frm => {
				OnFrm(x,nameof(FrmMountItemEdit),frmItem => {
					Type(frmItem,"textYpos","5");
					Press(frmItem,"butSave_Click");
				});
				Press(frm,"butAdd_Click");
				OpenSlot(frm,2);
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A slot is added to the layout of a mount and left above it",ArrangeMount,x => InLayout(x,frm => {
				Press(frm,"butAdd_Click");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A slot is added to the layout of a mount, which is then closed",ArrangeMount,x => {
				InLayout(x,frm => Press(frm,"butAdd_Click"));
				x.Say("Slots",MountItems.GetItemsForMount(x.Keys["mount"]).Count);
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A slot is moved and made smaller, its findings go along",x => {
				ArrangeFullMount(x);
				AddFinding(x.Keys["document"]);
			},x => InLayout(x,frm => {
				OnFrm(x,nameof(FrmMountItemEdit),frmItem => {
					Type(frmItem,"textXpos","20");
					Type(frmItem,"textWidth","120");
					Type(frmItem,"textRotate","90");
					Type(frmItem,"textToothNumbers","7-9");
					Press(frmItem,"butSave_Click");
				});
				OpenSlot(frm,0);
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("Two slots change their order",ArrangeFullMount,x => InLayout(x,frm => {
				Set(frm,"_selectedIndex",0);
				Press(frm,"butDown_Click");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("An empty slot is deleted, and the mount made larger",ArrangeMount,x => InLayout(x,frm => {
				OnFrm(x,nameof(FrmMountItemEdit),frmItem => Press(frmItem,"butDelete_Click"));
				OpenSlot(frm,1);
				Type(frm,"textVIntWidth","400");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A slot with a picture is not deleted",ArrangeMount,x => InLayout(x,frm => {
				OnFrm(x,nameof(FrmMountItemEdit),frmItem => Press(frmItem,"butDelete_Click"));
				OpenSlot(frm,0);
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1,ChangesNothing="the window refuses it" },
			new TrialAction("The text in a mount is changed",x => {
				ArrangeMount(x);
				x.Keys["text"]=MountItems.Insert(new MountItem { MountNum=x.Keys["mount"],ItemOrder=0,Xpos=10,Ypos=5,Width=100,Height=14,ToothNumbers="",TextShowing="Right",FontSize=10 });
			},x => InSlot(x,"text",frm => {
				Type(frm,"textTextShowing","Right side");
				Press(frm,"butSave_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The teeth of an old slot are changed",x => { },x => InSlot(x,"mountitem",frm => {
				Type(frm,"textToothNumbers","3");
				Press(frm,"butSave_Click");
			})) { KindsOf="mountitem",RowsLeftOut={ [7002303L]="its mount is gone, so no window shows it" },Permission=EnumPermType.ImagingModule },
			#endregion Its layout

			#region Pictures come in
			new TrialAction("A picture is imported into a slot",ArrangeMount,x => ImportIntoSlot(x,"slot2")) { Permission=CREATE },
			new TrialAction("A picture is imported into a slot that somebody else filled meanwhile",ArrangeMountAndPicture,x => ImportIntoSlot(x,"slot2")) { Permission=CREATE,Read=x => { },
				Between=x => ChangeLater(GetDocument(x,"single"),document => document.MountItemNum=x.Keys["slot2"]) },
			new TrialAction("A picture is pasted into a slot",ArrangeMountAndPicture,x => InMount(x,display => {
				display.SetIdxSelectedInMount(1);
				display.ToolBarPasteTypeAndKey(new NodeTypeAndKey(EnumImageNodeType.Document,x.Keys["single"]));
			})) { Permission=CREATE },
			new TrialAction("A picture is dropped into an empty slot",ArrangeMountAndPicture,x => Drop(x,1)) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is dropped on the picture in a slot",x => {
				ArrangeMountAndPicture(x);
				AddFinding(x.Keys["single"]);
				AddFinding(x.Keys["document"]);
			},x => Drop(x,0)) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is dropped beside the slots",ArrangeMountAndPicture,x => Drop(x,-1)) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("Three pictures are grouped into a grid",ArrangePictures,x => Group(x,frm => {
				Type(frm,"textColumns","2");
				Type(frm,"textDescription","Three together");
				Press(frm,"butOK_Click");
			})) { Permission=CREATE },
			new TrialAction("Three pictures are grouped into a layout of two, by their teeth",x => {
				ArrangePictures(x);
				AddMountDef();
			},x => {
				MountDefs.RefreshCache();
				Group(x,frm => {
					Get<WpfControls.UI.ListBox>(frm,"listLayouts").SelectedIndex=1+MountDefs.GetDeepCopy().FindIndex(y => y.Description==LAYOUT);
					Press(frm,"LayoutChanged");
					Press(frm,"butByTeeth_Click");
					Press(frm,"butOK_Click");
				});
			}) { Permission=CREATE },
			new TrialAction("Pictures are grouped of which somebody else deleted one meanwhile",ArrangePictures,x => {
				MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(new MountRegroup.GroupRequest { PatNum=x.Keys["patient"],GridColumns=2,DocCategory=ImagesActions.CATEGORY,
					Description="Three together",DateCreated=DateTime.Today.AddDays(-1).AddHours(9),ListDocumentsBySlot=((List<Document>)x.Kept["documents"]).Select(y => (Document?)y).ToList(),
					FuncSizeBitmap=y => new Size(320,240) });
				x.Say("Not grouped because",groupResult.Error);
			}) { Permission=CREATE,Read=x => x.Kept["documents"]=GetPictures(x),
				Between=x => ImageStore.DeleteDocuments(new[] { GetDocument(x,"document2") },GetFolder(GetPatient(x))),ChangesNothing="the program tells it and groups none" },
			#endregion Pictures come in

			#region Within the mount
			new TrialAction("A picture is dragged to an empty slot",ArrangeWithFinding,x => InMount(x,display => {
				display.SetCropPanAdj(EnumCropPanAdj.Pan);
				Drag(display,new PointF(90,100),new PointF(170,100),new PointF(250,100));
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("Two pictures change places",ArrangeFullMount,x => InMount(x,display => {
				display.SetCropPanAdj(EnumCropPanAdj.Pan);
				Drag(display,new PointF(90,100),new PointF(170,100),new PointF(250,100));
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("Two pictures change places while they are adjusted",ArrangeFullMount,x => InMount(x,display => {
				display.SetCropPanAdj(EnumCropPanAdj.Adj);
				Drag(display,new PointF(90,100),new PointF(170,100),new PointF(250,100));
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is adjusted in its slot",ArrangeWithFinding,x => InMount(x,display => {
				display.SetCropPanAdj(EnumCropPanAdj.Adj);
				Drag(display,new PointF(90,100),new PointF(96,96),new PointF(98,94));
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("An adjusted picture is dragged to an empty slot",x => {
				ArrangeMount(x);
				Change(GetDocument(x),document => {
					document.CropX=5;
					document.CropY=5;
					document.CropW=200;
					document.CropH=200;
				});
			},x => InMount(x,display => {
				display.SetCropPanAdj(EnumCropPanAdj.Adj);
				Drag(display,new PointF(90,100),new PointF(170,100),new PointF(250,100));
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture in a mount is flipped",ArrangeWithFinding,x => InMount(x,display => {
				display.SelectFromViewer(0);
				display.ToolBarFlip_Click();
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture in a mount is turned to the right",ArrangeWithFinding,x => InMount(x,display => {
				display.SelectFromViewer(0);
				display.ToolBarRotateR_Click();
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The size window fits a picture into its slot",ArrangeWithFinding,x => {
				OnFrm(x,nameof(FrmDocumentSizeMount),frm => {
					Type(frm,"textDegreesRotated","180");
					Press(frm,"butSave_Click");
				});
				InMount(x,display => {
					display.SelectFromViewer(0);
					display.ToolBarSize_Click();
				});
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The brightness of all pictures of a mount is set",ArrangeFullMount,x => InMount(x,display =>
				x.Say("Saved",display.ApplyAdjustToMount(20,220,new ImageAdjustSettings { Sharpen=30 })))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("The teeth of a picture and of its slot are picked",ArrangeMount,x => {
				x.Windows[nameof(FormToothPicker)]=form => {
					Type(form,"textTeeth","9");
					Get<OpenPmsDental.UI.CheckBox>(form,"checkSlot").Checked=true;
					Press(form,"butOK_Click");
				};
				InMount(x,display => display.EditTeeth(0));
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture in a mount is described",ArrangeMount,x => {
				OnFrm(x,nameof(FrmDocInfo),frm => {
					Type(frm,"textDescript","Taken twice");
					Press(frm,"butSave_Click");
				});
				InMount(x,display => {
					display.SelectFromViewer(0);
					display.ToolBarInfo_Click(null,EventArgs.Empty);
				});
			}) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture in a mount is deleted",ArrangeFullMount,x => InModuleMount(x,controlImages => {
				GetDisplay(controlImages).SelectFromViewer(0);
				Press(controlImages,"ToolBarDelete_Click");
			})) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			#endregion Within the mount

			#region Pictures go out
			new TrialAction("A picture is taken out of its slot",ArrangeWithFinding,x => InModuleMount(x,controlImages => {
				GetDisplay(controlImages).SelectFromViewer(0);
				Press(controlImages,"ToolBarUnmount_Click");
			})) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture is taken out of a slot that somebody else moved meanwhile",ArrangeMount,x =>
				x.Say("Taken out",MountRegroup.Unmount(GetMount(x),MountItems.GetOne(x.Keys["slot1"]),(Document)x.Kept["document"]))) { Permission=EDIT,DaysAgo=1,
				Read=x => x.Kept["document"]=GetDocument(x),Between=x => ChangeLater(GetDocument(x),document => document.MountItemNum=x.Keys["slot2"]) },
			new TrialAction("A picture that was taken out goes back into the empty slot",ArrangeUnmounted,x => Remount(x,"slot2")) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture that was taken out goes into a slot with a picture",x => {
				ArrangeUnmounted(x);
				AddFinding(x.Keys["document2"]);
			},x => Remount(x,"slot1")) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A picture that was taken out is deleted",ArrangeUnmounted,DeleteUnmounted) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator },
			new TrialAction("A picture that was taken out and that a sheet shows is not deleted",x => {
				ArrangeUnmounted(x);
				ShowInSheet(x,x.Keys["document2"]);
			},DeleteUnmounted) { Permission=DELETE,DaysAgo=1,User=TrialUser.Administrator,ChangesNothing="the sheet would lose it" },
			new TrialAction("A picture of a mount becomes a single one",ArrangeWithFinding,x => InModuleMount(x,controlImages =>
				Press(controlImages,"SaveAsSingleFromSlot",GetDisplay(controlImages),0))) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A mount is split into its pictures",ArrangeFullMount,Split) { Permission=EDIT,DaysAgo=1 },
			new TrialAction("A mount with a note and a picture that was taken out is split, and stays",x => {
				ArrangeUnmounted(x);
				Mount mount=GetMount(x);
				Mount mountOld=mount.Copy();
				mount.Note="Seen with the parents";
				Mounts.Update(mount,mountOld);
			},Split) { Permission=EDIT,DaysAgo=1 },
			#endregion Pictures go out

			#region Copied and moved
			new TrialAction("A mount is copied and pasted",x => {
				ArrangeUnmounted(x);
				AddLine(0,x.Keys["mount"]);
				AddFinding(x.Keys["document"]);
			},x => InMount(x,display => display.ToolBarPasteTypeAndKey(new NodeTypeAndKey(EnumImageNodeType.Mount,x.Keys["mount"])))) { Permission=CREATE },
			new TrialAction("A mount is copied to another patient without its drawings",x => {
				ArrangeFullMount(x);
				AddLine(0,x.Keys["mount"]);
			},x => x.SayKey("The copy","mount",ImageTransfer.CopyMount(GetMount(x),Patients.GetPat(x.Keys["other"]),CATEGORY_OTHER,doCopyDrawings:false,text => x.Say("Warning",text)).MountNum))
				{ Permission=CREATE },
			new TrialAction("A mount is moved to another patient",x => {
				ArrangeUnmounted(x);
				AddLine(0,x.Keys["mount"]);
				AddFinding(x.Keys["document"]);
			},x => ImagesActions.SayMoved(x,ImageTransfer.Move(GetMounted(x),GetMount(x),GetPatient(x),Patients.GetPat(x.Keys["other"])))) { Permission=DELETE,DaysAgo=1,
				User=TrialUser.Administrator },
			new TrialAction("A mount is moved into which somebody else put a picture meanwhile",ArrangeMountAndPicture,x =>
				ImagesActions.SayMoved(x,ImageTransfer.Move((List<Document>)x.Kept["documents"],GetMount(x),GetPatient(x),Patients.GetPat(x.Keys["other"])))) { Permission=DELETE,DaysAgo=1,
				User=TrialUser.Administrator,Read=x => x.Kept["documents"]=GetMounted(x),Between=x => ChangeLater(GetDocument(x,"single"),document => document.MountItemNum=x.Keys["slot2"]),ChangesNothing="the program tells it and moves nothing" },
			#endregion Copied and moved
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two people drop a picture into one slot",x => {
				ArrangeEmptyMount(x);
				x.Keys["one"]=AddPicture(x,"One");
				x.Keys["two"]=AddPicture(x,"Two",40);
			},x => DropIntoEmpty(x,"one"),x => DropIntoEmpty(x,"two"),x => {
				List<Document> listDocuments=Documents.GetAllWithPat(x.Keys["patient"]).ToList();
				x.Say("In the slot",listDocuments.Count(y => y.MountItemNum==x.Keys["slot1"]));
				x.Say("Single",listDocuments.Count(y => y.MountItemNum==0));
				x.Say("Slots",MountItems.GetItemsForMount(x.Keys["mount"]).Count);
			}) { Permission=EnumPermType.ImagingModule },
			new TrialRace("One describes a mount while another splits it",ArrangeFullMount,x => {
				Mount mount=GetMount(x);
				if(mount.MountNum==0) {
					x.Say("The mount","gone");
					return;
				}
				Mount mountOld=mount.Copy();
				mount.Description="Bitewings";
				Mounts.SaveInfo(mount,mountOld);
			},x => {
				MountRegroup.SplitResult splitResult=MountRegroup.ApplySplit(GetMount(x),GetMounted(x),GetSlotLabel,document => new Size(320,240));
				x.Say("Not split because",splitResult.Error);
			},x => {
				x.Say("The mount is there",Mounts.GetByNum(x.Keys["mount"]).MountNum!=0);
				x.Say("Single",Documents.GetAllWithPat(x.Keys["patient"]).Count(y => y.MountItemNum==0));
			}) { Permission=EnumPermType.ImagingModule },
			new TrialRace("One takes a picture out of its slot while another turns it",ArrangeMount,x =>
				x.Say("Taken out",MountRegroup.Unmount(GetMount(x),MountItems.GetOne(x.Keys["slot1"]),GetDocument(x))),x => InMount(x,display => {
					//Where it is on this screen, whatever the other one did since.
					display.SelectFromViewer(Array.FindIndex(Get<Document[]>(display,"_documentArrayShowing"),y => y?.DocNum==x.Keys["document"]));
					display.ToolBarRotateR_Click();
				}),x => {
				Document document=GetDocument(x);
				x.Say("Turned",document.DegreesRotated);
				x.Say("In a slot",document.MountItemNum==x.Keys["slot1"]);
				x.Say("Places",MountItems.GetItemsForMount(x.Keys["mount"]).Count);
				Rows.SayLines(x);
			}) { Permission=EnumPermType.ImagingModule },
		};

		#region How they begin
		private static void ArrangeMountDef(TrialContext trialContext) {
			ArrangePatients(trialContext);
			AddMountDef();
		}

		///<summary>A layout with a text, a scale and two slots, one of which turns what is taken there.</summary>
		private static void AddMountDef() {
			MountDef mountDef=new MountDef { Description=LAYOUT,ItemOrder=MountDefs.GetDeepCopy().Count,Width=320,Height=200,ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black,
				DefaultCat=ImagesActions.CATEGORY,ScaleValue="" };
			mountDef.ScaleValue=MountDefs.SetScale(20,1,"mm");
			long mountDefNum=MountDefs.Insert(mountDef);
			MountItemDefs.Insert(new MountItemDef { MountDefNum=mountDefNum,ItemOrder=0,Xpos=10,Ypos=5,Width=100,Height=14,ToothNumbers="",TextShowing="Right",FontSize=10 });
			MountItemDefs.Insert(new MountItemDef { MountDefNum=mountDefNum,ItemOrder=1,Xpos=10,Ypos=20,Width=140,Height=160,ToothNumbers="3",TextShowing="",RotateOnAcquire=90 });
			MountItemDefs.Insert(new MountItemDef { MountDefNum=mountDefNum,ItemOrder=2,Xpos=170,Ypos=20,Width=140,Height=160,ToothNumbers="14",TextShowing="" });
			MountDefs.RefreshCache();
		}

		private static void ArrangeWithFinding(TrialContext trialContext) {
			ArrangeMount(trialContext);
			AddFinding(trialContext.Keys["document"]);
		}

		private static void ArrangePictures(TrialContext trialContext) {
			ArrangePatients(trialContext);
			trialContext.Keys["document"]=AddPicture(trialContext,"First",toothNumbers:"14");
			trialContext.Keys["document2"]=AddPicture(trialContext,"Second",40,toothNumbers:"3");
			trialContext.Keys["document3"]=AddPicture(trialContext,"Third",80,toothNumbers:"");
			AddFinding(trialContext.Keys["document"]);
		}
		#endregion How they begin

		#region What staff do
		private static Mount GetMount(TrialContext trialContext) {
			return Mounts.GetByNum(trialContext.Keys["mount"]);
		}

		///<summary>The mount's own date decides who may delete it, and only a mount with pictures asks for a permission, so for that question they have to be there.</summary>
		private static void PutMountBack(TrialContext trialContext) {
			OpenPmsDentalBusiness.Crud.MountCrud.Insert((Mount)trialContext.Kept["mount"],true);
			foreach(MountItem mountItem in (List<MountItem>)trialContext.Kept["slots"]) {
				OpenPmsDentalBusiness.Crud.MountItemCrud.Insert(mountItem,true);
			}
			foreach(Document document in (List<Document>)trialContext.Kept["pictures"]) {
				OpenPmsDentalBusiness.Crud.DocumentCrud.Insert(document,true);
			}
		}

		///<summary>As ControlImages names a slot in the description of a picture that becomes a single one.</summary>
		private static string GetSlotLabel(MountItem mountItem) {
			return MountRegroup.GetSlotLabel(MountItemGuides.GetForMountItem(mountItem.MountItemNum)?.GuideLabel,
				string.IsNullOrWhiteSpace(mountItem.ToothNumbers) ? "" : Tooth.DisplayRange(mountItem.ToothNumbers),mountItem.ItemOrder);
		}

		private static List<Document> GetPictures(TrialContext trialContext) {
			return new[] { "document","document2","document3" }.Select(x => GetDocument(trialContext,x)).ToList();
		}

		///<summary>The pictures of the mount, those beside its slots too.</summary>
		private static List<Document> GetMounted(TrialContext trialContext) {
			return Documents.GetDocumentsForMountItems(MountItems.GetItemsForMount(trialContext.Keys["mount"])).Where(x => x!=null).ToList();
		}

		///<summary>Info of the mount on the screen, none of its pictures being selected.</summary>
		private static void InInfo(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmMountEdit),action);
			InMount(trialContext,display => display.ToolBarInfo_Click(null,EventArgs.Empty));
		}

		///<summary>An old mount can be in a category that is gone.</summary>
		private static void SelectWhenNone(object frm) {
			WpfControls.UI.ListBox listBox=Get<WpfControls.UI.ListBox>(frm,"listCategory");
			if(listBox.SelectedIndex==-1) {
				listBox.SelectedIndex=0;
			}
		}

		private static void InLayout(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmMountLayoutEdit),action);
			InInfo(trialContext,frm => {
				Press(frm,"butLayout_Click");
				Press(frm,"butSave_Click");
			});
		}

		///<summary>A double click on a slot in the layout.</summary>
		private static void OpenSlot(object frm,int idx) {
			Set(frm,"_selectedIndex",idx);
			Press(frm,"panelDrawing_MouseDoubleClick",null,null);
		}

		///<summary>Both ways to it, Layout of the mount's window and a double click on a text, ask the same first.</summary>
		private static void InSlot(TrialContext trialContext,string key,Action<object> action) {
			MountItem mountItem=MountItems.GetOne(trialContext.Keys[key]);
			Mount mount=Mounts.GetByNum(mountItem.MountNum);
			if(!ImageSignaturePermissions.IsAuthorizedToEditMount(mount,Documents.GetDocumentsForMountItems(MountItems.GetItemsForMount(mount.MountNum)))) {
				return;
			}
			OnFrm(trialContext,nameof(FrmMountItemEdit),action);
			trialContext.Say("Saved",new FrmMountItemEdit { MountItemCur=mountItem }.ShowDialog());
		}

		///<summary>As Import does with an empty slot selected.</summary>
		private static void ImportIntoSlot(TrialContext trialContext,string slot) {
			MountItem mountItem=MountItems.GetOne(trialContext.Keys[slot]);
			Document document=ImageStore.Import(ImagesFiles.PictureBytes(shade:120),ImagesActions.CATEGORY,ImageType.Radiograph,GetPatient(trialContext),"image/png",".png",actionFields:x => {
				x.MountItemNum=mountItem.MountItemNum;
				x.ToothNumbers=mountItem.ToothNumbers;
			});
			trialContext.SayKey("New","document",document.DocNum);
		}

		private static void Drop(TrialContext trialContext,int idxSlot) {
			InModuleMount(trialContext,controlImages => Press(controlImages,"DropIntoMount",GetDisplay(controlImages),trialContext.Keys["single"],idxSlot));
		}

		///<summary>Dropped on the slot while the screen shows it empty.</summary>
		private static void DropIntoEmpty(TrialContext trialContext,string key) {
			MountRegroup.DropResult dropResult=MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=GetDocument(trialContext,key),MountNum=trialContext.Keys["mount"],
				MountItemNumSlot=trialContext.Keys["slot1"],DocumentInSlotSeen=null,FuncSizeBitmap=x => new Size(320,240) });
			trialContext.Say("Not dropped because",dropResult.Error);
		}

		///<summary>As the menu does with three pictures selected in the list.</summary>
		private static void Group(TrialContext trialContext,Action<object> action) {
			OnFrm(trialContext,nameof(FrmMountGroup),action);
			string folder=GetFolder(GetPatient(trialContext));
			FrmMountGroup frmMountGroup=new FrmMountGroup(trialContext.Keys["patient"],GetPictures(trialContext),x => null,x => ImageStore.GetImageSize(x,folder),hasDrawings:false);
			frmMountGroup.ShowDialog();
			if(!frmMountGroup.IsDialogOK || frmMountGroup.GroupRequestResult==null) {
				trialContext.Say("Grouped",false);
				return;
			}
			MountRegroup.GroupResult groupResult=MountRegroup.ApplyGroup(frmMountGroup.GroupRequestResult);
			trialContext.Say("Not grouped because",groupResult.Error);
			trialContext.SayKey("The mount","mount",groupResult.MountNum);
		}

		private static void Remount(TrialContext trialContext,string slot) {
			InModuleMount(trialContext,controlImages => {
				ControlImageDisplay controlImageDisplay=GetDisplay(controlImages);
				controlImageDisplay.SetIdxSelectedInMount(controlImageDisplay.GetIdxOfMountItem(trialContext.Keys[slot]));
				WpfControls.UI.UnmountedObj unmountedObj=controlImageDisplay.GetUmountedObjs().Single();
				Press(controlImages,"unmountedBar_Remount",null,unmountedObj);
			});
		}

		private static void DeleteUnmounted(TrialContext trialContext) {
			WpfControls.UI.UnmountedBar unmountedBar=new WpfControls.UI.UnmountedBar();
			unmountedBar.SetObjects(new List<WpfControls.UI.UnmountedObj> { new WpfControls.UI.UnmountedObj { MountItem_=MountItems.GetOne(trialContext.Keys["unmounted"]),
				Document_=GetDocument(trialContext,"document2") } });
			Press(unmountedBar,"butDelete_Click");
		}

		private static void Split(TrialContext trialContext) {
			InModuleMount(trialContext,controlImages => Press(controlImages,"SplitMount",GetMount(trialContext)));
		}
		#endregion What staff do
	}
}
