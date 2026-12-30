using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using WpfControls.UI;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FrmMountEdit : FrmODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public Mount MountCur=null;
		///<summary>PII-MASK: of the patient whose picture it is. Null: no digit of a text is shown to a user who may not see everything.</summary>
		public PictureTextMask TextMask;
		List<Def> _listDefsImageCats;

		///<summary></summary>
		public FrmMountEdit(){
			InitializeComponent();
			_textLimits.Set<Mount>(textDescription,nameof(Mount.Description));
			_textLimits.Set<Mount>(textNote,nameof(Mount.Note));
			Load+=FrmMountEdit_Load;
			PreviewKeyDown+=FrmMountEdit_PreviewKeyDown;
		}

		private void FrmMountEdit_Load(object sender,EventArgs e) {
			Lang.F(this);
			_listDefsImageCats=Defs.GetDefsForCategory(DefCat.ImageCats,true);
			for(int i=0;i<_listDefsImageCats.Count;i++){
				listCategory.Items.Add(_listDefsImageCats[i].ItemName);
				if(_listDefsImageCats[i].DefNum==MountCur.DocCategory){
					listCategory.SelectedIndex=i;
				}
			}
			Def def=Defs.GetDef(DefCat.ImageCats,MountCur.DocCategory);
			if(listCategory.SelectedIndex==-1 && def!=null) {//hidden since: the mount stays in it until another category is chosen
				_listDefsImageCats.Add(def);
				listCategory.Items.Add(def.ItemName+" "+Lang.g("Defs","(hidden)"));
				listCategory.SelectedIndex=_listDefsImageCats.Count-1;
			}
			textDate.Text=MountCur.DateCreated.ToShortDateString();
			textTime.Text=MountCur.DateCreated.ToShortTimeString();
			comboProv.Items.AddProvNone();
			comboProv.Items.AddProvsAbbr(Providers.GetDeepCopy());
			comboProv.SetSelectedProvNum(MountCur.ProvNum);
			textDescription.Text=MountCur.Description;
			textNote.Text=MountCur.Note;
			butColorBack.ColorBack=ColorOD.ToWpf(MountCur.ColorBack);
			butColorFore.ColorBack=ColorOD.ToWpf(MountCur.ColorFore);
			butColorTextBack.ColorBack=ColorOD.ToWpf(MountCur.ColorTextBack);
			if(MountCur.ColorTextBack.A==0){//Transparent
				checkTransparent.Checked=true;
				butColorTextBack.ColorBack=ColorOD.ToWpf(MountCur.ColorBack);
			}
			checkFlipOnAcquire.Checked=MountCur.FlipOnAcquire;
			checkAdjModeAfterSeries.Checked=MountCur.AdjModeAfterSeries;
		}

		///<summary>Image Edit for the mount's date, and Signed Image Edit when one of its images is signed. Shows why not.</summary>
		private bool IsAuthorizedToEdit(){
			List<Document> listDocuments=null;
			return ImageSaveL.TryRead(() => listDocuments=ImageRecords.GetDocumentsInMount(MountCur.MountNum,MountCur.PatNum))
				&& ImageSignaturePermissions.IsAuthorizedToEditMount(MountCur,listDocuments);
		}

		private void butLayout_Click(object sender,EventArgs e) {
			if(!IsAuthorizedToEdit()){
				return;//that window saves as it is used
			}
			FrmMountLayoutEdit frmMountLayoutEdit=new FrmMountLayoutEdit();
			frmMountLayoutEdit.MountCur=MountCur;
			frmMountLayoutEdit.TextMask=TextMask;
			if(!ImagesCalls.IsOn()){
				frmMountLayoutEdit.ShowDialog();
				return;
			}
			//MA-ROUTE-IMAGES: what is done in that window is saved together, with its Save button
			MountLayoutDraft mountLayoutDraft=null;
			if(!SetupListsL.TrySave(() => mountLayoutDraft=new MountLayoutDraft(MountCur.MountNum))){
				return;
			}
			int width=MountCur.Width;
			int height=MountCur.Height;
			using(mountLayoutDraft){
				frmMountLayoutEdit.ShowDialog();
			}
			if(!frmMountLayoutEdit.IsDialogOK){
				MountCur.Width=width;
				MountCur.Height=height;
			}
		}

		private void butColorBack_Click(object sender, System.EventArgs e) {
			FrmColorDialog frmColorDialog=new FrmColorDialog();
			frmColorDialog.Color=butColorBack.ColorBack;
			frmColorDialog.ShowDialog();
			butColorBack.ColorBack=frmColorDialog.Color;
		}

		private void butColorFore_Click(object sender, System.EventArgs e) {
			FrmColorDialog frmColorDialog=new FrmColorDialog();
			frmColorDialog.Color=butColorFore.ColorBack;
			frmColorDialog.ShowDialog();
			butColorFore.ColorBack=frmColorDialog.Color;
		}

		private void butColorTextBack_Click(object sender, System.EventArgs e) {
			FrmColorDialog frmColorDialog=new FrmColorDialog();
			frmColorDialog.Color=butColorTextBack.ColorBack;
			frmColorDialog.ShowDialog();
			if(frmColorDialog.IsDialogCancel){
				//if Transparent was checked, it can stay checked.
				return;
			}
			checkTransparent.Checked=false;
			butColorTextBack.ColorBack=frmColorDialog.Color;
		}

		private void checkTransparent_Click(object sender,EventArgs e) {
			if(checkTransparent.Checked==true){
				butColorTextBack.ColorBack=butColorBack.ColorBack;//interpreted by user as transparent
			}
			else{
				//they can also do the same thing by editing the color, and the box will automatically uncheck.
				butColorTextBack.ColorBack=butColorBack.ColorBack;
			}
		}

		private void FrmMountEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(listCategory.SelectedIndex==-1){
				MsgBox.Show(this,"Please select a category.");
				return;
			}
			if(!textDate.IsValid()) {
				MessageBox.Show(Lang.g(this,"Please fix data entry errors first."));
				return;
			}
			if(textDate.Text=="") {
				MsgBox.Show(this,"Please enter a date.");
				return;
			}
			if(textTime.Text=="") {
				MsgBox.Show(this,"Please enter a time.");
				return;
			}
			try {
				DateTime dateTime=DateTime.Parse(textTime.Text);
			}
			catch {
				MsgBox.Show(this,"Please enter a valid time.");
				return;
			}
			Mount mount=MountCur.Copy();
			mount.DocCategory=_listDefsImageCats[listCategory.SelectedIndex].DefNum;
			if(textDate.Text!=MountCur.DateCreated.ToShortDateString() || textTime.Text!=MountCur.DateCreated.ToShortTimeString()) {//else the seconds are kept
				mount.DateCreated=PIn.DateT(textDate.Text+" "+textTime.Text);
			}
			mount.ProvNum=comboProv.GetSelectedProvNum();
			mount.Description=textDescription.Text;
			mount.Note=textNote.Text;
			mount.ColorBack=ColorOD.FromWpf(butColorBack.ColorBack);
			mount.ColorFore=ColorOD.FromWpf(butColorFore.ColorBack);
			if(checkTransparent.Checked==true){
				mount.ColorTextBack=System.Drawing.Color.Transparent;
			}
			else{
				mount.ColorTextBack=ColorOD.FromWpf(butColorTextBack.ColorBack);
			}
			mount.FlipOnAcquire=checkFlipOnAcquire.Checked==true;
			mount.AdjModeAfterSeries=checkAdjModeAfterSeries.Checked==true;
			//new mounts are never added here, so it's never an insert
			if(Mounts.IsInfoChanged(mount,MountCur)) {
				if(!IsAuthorizedToEdit()) {
					return;
				}
				//The same rule as Item Info: a later date would let somebody delete a mount that is locked by its date.
				if(!ImageSignaturePermissions.IsDateChangeAllowed(MountCur.DateCreated,mount.DateCreated)) {
					MessageBox.Show(Lang.g(this,"Not allowed to future date this mount from")+": "
						+"\r\n"+MountCur.DateCreated.ToString()+" to "+mount.DateCreated.ToString()
						+"\r\n\r\n"+Lang.g(this,"A user with the SecurityAdmin permission must grant you access for")
						+":\r\n"+GroupPermissions.GetDesc(EnumPermType.ImageDelete));
					return;
				}
				if(ImageSaveL.Save(() => Mounts.SaveInfo(mount,MountCur))==EnumImageSaved.Refused) {
					return;
				}
			}
			IsDialogOK=true;
		}

	}
}