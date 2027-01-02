// READS-S3 (docs/port-notes/READS-S3.md; docs/specs/api-reads.md, section 15): the Family module with its patient read through the OpenPMS API: one question for everything it shows, asked for in the
// background (ApiScreen). The module says whom it shows and draws what comes; it never waits. What changes anywhere comes by itself, and what is saved here comes with the save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDental {
	public partial class ControlFamily:IHoldsCommands {
		///<summary>Null until the first patient is asked for, and for good while the module is read from the database.</summary>
		private ApiScreen<FamilyModuleQuestion,FamilyModuleData>? _apiScreenFamily;
		private ScreenLoadNotice? _screenLoadNotice;
		private ScreenNoticePanel? _screenNoticePanel;
		///<summary>What follows the drawing waits for it already.</summary>
		private bool _isAfterAsked;
		private int _countFamilyDraws;
		///<summary>Chosen in this module and not yet in the main window: a row of the super family or of the clones is no whole patient, so the patient is loaded first.</summary>
		private long _patNumToSelect;
		///<summary>Of a click on another family member, whose second click falls on the notice while they are on the way.</summary>
		private readonly SecondClick _secondClickFamily=new SecondClick();
		///<summary>The family member who was clicked last, until somebody else is asked for; 0 for none.</summary>
		private long _patNumFamilyClicked;
		///<summary>Edit Patient was asked for with a double click before they were here: it opens once they are shown. 0 for none.</summary>
		private long _patNumToEdit;
		///<summary>The answer is that of a deleted chart: nothing of it is drawn.</summary>
		private bool _isShownDeleted;
		///<summary>What was tried once for the patient shown is not tried again at each refresh.</summary>
		private readonly HashSet<long> _hashSetInsSubNumsRepaired=new HashSet<long>();
		private bool _isDiscountDropTried;
		private int _countPictures;
		private long _docNumPicture;
		private DateTime _dateTPicture;

		///<summary>READS-ASOF: until when what is shown is known to be right, for the line across the main window; null while nothing is, or the module is read from the database.</summary>
		public ApiShownAsOf? ShownAsOf => IsReadThroughApi ? _apiScreenFamily?.ShownAsOf : null;

		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Patients);

		///<summary>Somebody was chosen, and the answer is on its way: there is nobody yet to work on. The grids and toolbars raise nothing then (HeldCommands).</summary>
		public bool IsHoldingCommands => IsReadThroughApi && _patient==null && _apiScreenFamily?.Question!=null;

		///<summary>Around what a handler saves: the answer of a save brings the module. Null, which does nothing, while the module is read from the database.</summary>
		private ApiSaveScope? SavesOfFamily() {
			return ApiSaveScope.For(_apiScreenFamily?.Saved);
		}

		#region Asking
		///<summary>ModuleSelected. For the patient that is shown it costs no call unless something changed; isAnew asks in any case.</summary>
		private void FamilyAsk(long patNum,bool isAnew=false) {
			ApiScreen<FamilyModuleQuestion,FamilyModuleData> apiScreen=GetFamilyScreen();
			if(_patNumToSelect!=patNum) {
				_patNumToSelect=0;
			}
			if(_patNumFamilyClicked!=patNum) {
				_patNumFamilyClicked=0;
			}
			if(_patNumToEdit!=patNum) {
				_patNumToEdit=0;
			}
			if(patNum==0) {
				FamilyClear();
				ModuleSelectedEnd(patNum);
				return;
			}
			FamilyModuleQuestion familyModuleQuestion=new FamilyModuleQuestion(patNum,FamilyModuleQuestion.GetPartsShown());
			if(!familyModuleQuestion.Equals(apiScreen.Question) || apiScreen.IsOfAnotherSignIn) {
				RefreshModuleData(0);//nothing works on the patient before any more, though the drawing stays for a moment
				_isAfterAsked=false;
				_hashSetInsSubNumsRepaired.Clear();
				_isDiscountDropTried=false;
			}
			//Saved past the API, nothing says that something changed.
			apiScreen.Ask(familyModuleQuestion,isAnew || PatientCalls.IsDirect() || !InsuranceCalls.IsOn());
			if(_isAfterAsked) {
				return;
			}
			_isAfterAsked=true;
			int countDraws=_countFamilyDraws;
			apiScreen.WhenShown(() => FamilyAfter(countDraws));
		}

		///<summary>For the Refresh of the notice line.</summary>
		public void RefreshFamilyAnew() {
			if(IsReadThroughApi && _apiScreenFamily?.Question is FamilyModuleQuestion familyModuleQuestion) {
				FamilyAsk(familyModuleQuestion.PatNum,isAnew:true);
			}
		}

		private ApiScreen<FamilyModuleQuestion,FamilyModuleData> GetFamilyScreen() {
			if(_apiScreenFamily==null) {
				_=Handle;//BeginInvoke needs it
				_screenNoticePanel=new ScreenNoticePanel(LayoutManager,GetNoticeBounds);
				LayoutManager.Add(_screenNoticePanel,this);
				gridFamily.MouseDown+=(sender,e) => _secondClickFamily.NoteFirst(gridFamily,e);
				_screenNoticePanel.MouseDown+=(sender,e) => {
					if(_secondClickFamily.IsSecond(_screenNoticePanel,e) && IsHoldingCommands && _screenNoticePanel.Kind!=ScreenLoadNoticeKind.Failed && _patNumFamilyClicked==_apiScreenFamily!.Question!.PatNum) {
						_patNumToEdit=_patNumFamilyClicked;
					}
				};
				_screenLoadNotice=new ScreenLoadNotice(TimeProvider.System,FamilyInvoke,FamilyNoticeShow,Lan.g(this,"Loading..."));
				_apiScreenFamily=new ApiScreen<FamilyModuleQuestion,FamilyModuleData>(new ApiScreenSurroundings { ActionInvoke=FamilyInvoke },"The Family module",(x,y) => new FamilyModuleData(x,y),
					FamilyDraw,FamilyStateChanged);
				Disposed+=(sender,e) => {
					_apiScreenFamily.Dispose();
					_screenLoadNotice.Dispose();
				};
			}
			return _apiScreenFamily;
		}

		private void FamilyInvoke(Action action) {
			BeginInvoke(action);
		}

		///<summary>No patient.</summary>
		private void FamilyClear() {
			_apiScreenFamily?.Leave();
			_isAfterAsked=false;
			_patNumFamilyClicked=0;
			_patNumToEdit=0;
			_screenLoadNotice?.Tell(ScreenLoadState.Shown);
			RefreshModuleData(0);
			RefreshModuleScreen();
		}

		///<summary>Somebody chosen in one of this module's lists.</summary>
		private void SelectPatientHere(Patient patient) {
			if(IsReadThroughApi) {
				SelectPatientHere(patient.PatNum);
				return;
			}
			GlobalFormOpenDental.PatientSelected(patient,false);
			ModuleSelected(patient.PatNum);
		}

		///<summary>Shows the patient here, and then tells the main window.</summary>
		private void SelectPatientHere(long patNum) {
			if(IsReadThroughApi) {
				_patNumToSelect=patNum;
				ModuleSelected(patNum);
				return;
			}
			ModuleSelected(patNum);
			GlobalFormOpenDental.PatientSelected(_patient,false);
		}

		///<summary>With every column, for a window that shows, changes or compares the patient: what the module shows can be without the birth date, and with a masked Social Security number. Out of the family, which the same click nearly always needs too: one question (CLICKS).</summary>
		private Patient GetPatientWhole() {
			return IsReadThroughApi ? GetFamilyWhole().GetPatient(_patient.PatNum)??_patient : _patient;
		}

		private Family GetFamilyWhole() {
			return IsReadThroughApi ? Patients.GetFamily(_patient.PatNum) : _family;
		}
		#endregion Asking

		#region Showing
		///<summary>An answer. It must not save or wait.</summary>
		private void FamilyDraw(FamilyModuleData familyModuleData) {
			_countFamilyDraws++;
			TakeLoadData(familyModuleData.LoadData);
			_isShownDeleted=_patient.PatStatus==PatientStatus.Deleted;
			if(_isShownDeleted) {
				RefreshModuleData(0);
			}
			RefreshModuleScreen();
		}

		///<summary>What follows the drawing of a patient that was asked for. countDraws: of when it was asked for.</summary>
		private void FamilyAfter(int countDraws) {
			_isAfterAsked=false;
			long patNum=_apiScreenFamily!.Question!.PatNum;
			if(countDraws==_countFamilyDraws) {//nothing new came: what the setup says of the drawing may have changed all the same
				FamilyDraw(_apiScreenFamily.Shown!);
			}
			if(_isShownDeleted) {
				PatientIsGone(patNum);
				return;
			}
			if(_patNumToSelect==patNum) {
				_patNumToSelect=0;
				GlobalFormOpenDental.PatientSelected(_patient,false);
			}
			if(_patient==null || _patient.PatNum!=patNum) {
				return;//what follows a choice of patient (automation, a pop-up) brought another
			}
			ModuleSelectedEnd(patNum);
			MendInsurance();
			if(_patNumToEdit==patNum) {
				FamilyInvoke(FamilyEditAsked);//once the screen has done with this answer: it can be a window that waits
			}
		}

		///<summary>The double click of before, on whoever is shown now. The right to edit a patient is asked for here, as at any double click.</summary>
		private void FamilyEditAsked() {
			long patNum=_patNumToEdit;
			_patNumToEdit=0;
			if(patNum!=0 && !IsDisposed && Visible && _patient?.PatNum==patNum && FindForm()?.CanFocus==true) {//else a message or another window that waits is open over the program meanwhile
				gridFamily_CellDoubleClick(gridFamily,new ODGridClickEventArgs(0,gridFamily.GetSelectedIndex(),MouseButtons.Left));
			}
		}

		private void PatientIsGone(long patNum) {
			MsgBox.Show("Selected patient has been deleted by another workstation.");
			PatientL.RemoveFromMenu(patNum);
			ShowNobody();
		}

		private void ShowNobody() {
			GlobalFormOpenDental.PatientSelected(new Patient(),false);
			ModuleSelected(0);
		}

		///<summary>A subscription whose plan is gone, and a discount plan beside insurance: what the program mends while it shows a patient. Each comes with its save.</summary>
		private void MendInsurance() {
			FamilyModuleData? familyModuleData=_apiScreenFamily?.Shown;
			if(!InsuranceCalls.IsOn() || familyModuleData==null) {
				return;
			}
			using ApiSaveScope? apiSaveScope=SavesOfFamily();
			foreach(long insSubNum in familyModuleData.ListInsSubNumsToRepair.Where(_hashSetInsSubNumsRepaired.Add)) {
				CoverageCalls.Repair(insSubNum);
			}
			if(HasDiscountPlanBesideInsurance() && !_isDiscountDropTried) {
				_isDiscountDropTried=true;
				DropDiscountForInsuranceRouted();
			}
		}

		private void FamilyStateChanged(ScreenLoadState screenLoadState,Exception? exception) {
			string text="";
			if(screenLoadState==ScreenLoadState.Failed) {
				_patNumToEdit=0;//the answer can come minutes later, when nobody expects a window any more
				ApiException? apiException=exception as ApiException;
				long patNum=_apiScreenFamily!.Question!.PatNum;
				if(apiException?.Status==404 || apiException?.Code=="patient_archived") {//for this user there is no such patient
					bool isGone=apiException.Status==404;
					FamilyInvoke(() => {
						if(_apiScreenFamily.Question?.PatNum!=patNum) {
							return;
						}
						if(isGone) {
							PatientIsGone(patNum);
							return;
						}
						ShowNobody();
					});
					return;
				}
				text=Lan.g(this,"The patient cannot be shown now.")+"\r\n"+ApiException.GetNoticeText(apiException)+"\r\n\r\n"
					+Lan.g(this,"Open PMS keeps trying. The patient shows here as soon as there is an answer.");
			}
			_screenLoadNotice!.Tell(screenLoadState,text);
		}

		private void FamilyNoticeShow(ScreenLoadNoticeKind screenLoadNoticeKind,string text) {
			if(screenLoadNoticeKind==ScreenLoadNoticeKind.Loading || screenLoadNoticeKind==ScreenLoadNoticeKind.Failed) {
				RefreshModuleScreen();//nothing of the patient before stays, and no button works
			}
			_screenNoticePanel!.SetNotice(screenLoadNoticeKind,text);
		}

		///<summary>While the answer is on its way in the usual time everything is covered, and stays as it was; afterwards the toolbar shows, with its buttons off.</summary>
		private Rectangle GetNoticeBounds(ScreenLoadNoticeKind screenLoadNoticeKind) {
			int top=screenLoadNoticeKind==ScreenLoadNoticeKind.Waiting ? 0 : toolBarMain.Bottom;
			return new Rectangle(0,top,Width,Math.Max(0,Height-top));
		}

		///<summary>The module's size changed.</summary>
		private void FamilyNoticeLayout() {
			_screenNoticePanel?.Place();
		}

		///<summary>The patient's picture, from its folder in the background. The same picture is not read again.</summary>
		private void FamilyLoadPicture() {
			Document? document=_patient==null ? null : _loadData.PatPict;
			if(document!=null && document.DocNum==_docNumPicture && document.DateTStamp==_dateTPicture) {
				return;
			}
			int countPictures=++_countPictures;
			_docNumPicture=document?.DocNum??0;
			_dateTPicture=document?.DateTStamp??DateTime.MinValue;
			pictureBoxPat.Image?.Dispose();
			pictureBoxPat.Image=null;
			pictureBoxPat.TextNullImage=Lan.g(this,"Patient Picture Unavailable");
			if(_patient==null || PrefC.AtoZfolderUsed==DataStorageType.InDatabase) {
				return;
			}
			Patient patient=_patient.Copy();//its folder is made, and named, when it has none
			System.Threading.Tasks.Task.Run(() => {
				Bitmap? bitmap=null;
				try {
					string patFolder=ImageStore.GetPatientFolder(patient,ImageStore.GetPreferredAtoZpath());
					if(patFolder!="" || OpenPmsDentalBusiness.Api.ImagesArea.ImageFiles.IsOn) {
						bitmap=Documents.GetPatPict(patient.PatNum,patFolder,document);
					}
					FamilyInvoke(() => {
						if(IsDisposed || countPictures!=_countPictures) {
							bitmap?.Dispose();
							return;
						}
						pictureBoxPat.Image=bitmap;
					});
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {//no folder, no file, or the module closed meanwhile: as without a picture
					bitmap?.Dispose();
					ApiLog.Write("The Family module: the patient's picture was not read: "+ex.GetType().Name);
				}
			});
		}
		#endregion Showing

		#region Commands
		///<summary>A move of the patient. Through the OpenPMS API the refusal says that the family is with a collection agency; then staff are asked, and the move is made when they go on.</summary>
		private void TryMove(Action<bool> actionMove) {
			if(!IsReadThroughApi) {
				SetupListsL.TrySave(() => actionMove(_isMoveWithTsiConfirmed));
				return;
			}
			bool isAsked=false;
			SetupListsL.TrySave(() => {
				try {
					actionMove(false);
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code=="sent_to_collections") {
					isAsked=true;
				}
			});
			if(isAsked && AskMoveWithTsi()) {
				SetupListsL.TrySave(() => actionMove(true));
			}
		}

		///<summary>The clones come with the module, the original first.</summary>
		private bool IsShownPatientAClone() {
			if(!IsReadThroughApi) {
				return PatientLinks.IsPatientAClone(_patient.PatNum);
			}
			return _loadData.ListPatientsClones.Count>1 && _loadData.ListPatientsClones[0].PatNum!=_patient.PatNum;
		}

		///<summary>The clone group as the module shows it goes along: one that somebody has changed since is not broken unseen.</summary>
		private void BreakClonesShown() {
			using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.OfNums(OpenPmsDentalBusiness.Api.ApiOperations.BreakPatientClones,IsReadThroughApi ? _loadData.ListPatientsClones.Select(x => x.PatNum) : null).Begin();
			SetupListsL.TrySave(() => Patients.BreakClones(_patient));
		}

		///<summary>Null while the module is read from the database: the window asks for them.</summary>
		private List<long>? GetPatNumsClones() {
			return IsReadThroughApi ? _loadData.ListPatientsClones.Skip(1).Select(x => x.PatNum).ToList() : null;
		}
		#endregion Commands

		#region For the main window
		///<summary>Whether the pop-ups of the patient come with this module, which is on the screen: the main window then need not ask for them.</summary>
		public bool IsBringingPopups(long patNum) {
			return IsReadThroughApi && Visible && _apiScreenFamily?.Question?.PatNum==patNum;
		}

		///<summary>Once the patient is shown. Not at all when another is chosen first.</summary>
		public void WhenPopupsHere(Action<List<Popup>> action) {
			_apiScreenFamily!.WhenShown(() => action(_apiScreenFamily.Shown!.ListPopups.ToList()));
		}
		#endregion For the main window
	}
}
