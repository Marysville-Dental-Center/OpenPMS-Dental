// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.12 and 4.6): Setup > Forms and Notes > eForms while layouts are saved through the OpenPMS API: the designer edits a draft, which it
// saves whole before it closes; Cancel leaves nothing behind.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDental {
	public partial class FrmEFormDefs {
		private void EditRouted(long eFormDefNum) {
			EFormDefRead? eFormDefRead=null;
			if(!SetupListsL.TrySave(() => eFormDefRead=LayoutSaves.ReadEFormDef(eFormDefNum))) {
				return;
			}
			using EFormDefDraft eFormDefDraft=EFormDefDraft.Open(eFormDefRead!.ListLanguagePats);
			FrmEFormDefEdit frmEFormDefEdit=ShowDesigner(eFormDefRead.EFormDef,eFormDefDraft,eFormDefRead.ETag);
			if(frmEFormDefEdit.IsDialogCancel) {
				return;
			}
			if(frmEFormDefEdit.IsDeleted && !SetupListsL.TrySave(() => LayoutSaves.DeleteEFormDef(eFormDefNum))) {
				return;
			}
			RefreshRouted(eFormDefNum);
		}

		///<summary>eFormDef: blank or a built-in one, with its fields.</summary>
		private void AddRouted(EFormDef eFormDef) {
			using EFormDefDraft eFormDefDraft=EFormDefDraft.Open(new List<LanguagePat>());
			eFormDef.ListEFormFieldDefs.ForEach(x => EFormFieldDefs.Insert(x));//their numbers in the draft
			FrmEFormDefEdit frmEFormDefEdit=ShowDesigner(eFormDef,eFormDefDraft,"");
			if(frmEFormDefEdit.IsDialogCancel || frmEFormDefEdit.IsDeleted) {
				return;
			}
			RefreshRouted(eFormDef.EFormDefNum);
		}

		private void DuplicateRouted(long eFormDefNum) {
			EFormDef? eFormDef=null;
			if(!SetupListsL.TrySave(() => {
				EFormDefRead eFormDefRead=LayoutSaves.ReadEFormDef(eFormDefNum);
				eFormDef=eFormDefRead.EFormDef;
				eFormDef.Description=TextFit.WithEnd(eFormDef.Description," Copy",ColumnWidths.Get<EFormDef>(nameof(EFormDef.Description)));
				new EFormDefWindowSave(0,"").Save(eFormDef,eFormDefRead.ListLanguagePats);
			}))
			{
				return;
			}
			RefreshRouted(eFormDef!.EFormDefNum);
		}

		private static FrmEFormDefEdit ShowDesigner(EFormDef eFormDef,EFormDefDraft eFormDefDraft,string eTag) {
			FrmEFormDefEdit frmEFormDefEdit=new FrmEFormDefEdit();
			frmEFormDefEdit.EFormDefCur=eFormDef;
			EFormDefWindowSave eFormDefWindowSave=new EFormDefWindowSave(eTag=="" ? 0 : eFormDef.EFormDefNum,eTag);
			frmEFormDefEdit.FuncSaveRouted=() => SetupListsL.TrySave(() => eFormDefWindowSave.Save(eFormDef,eFormDefDraft.GetAll()));
			frmEFormDefEdit.ShowDialog();
			return frmEFormDefEdit;
		}

		private void RefreshRouted(long eFormDefNumSelected) {
			EFormDefs.RefreshCache();
			EFormFieldDefs.RefreshCache();
			LanguagePats.RefreshCache();
			_isChanged=true;
			FillGrid();
			int idx=_listEFormDefs.FindIndex(x => x.EFormDefNum==eFormDefNumSelected);
			if(idx>-1) {
				gridMain.SetSelected(idx);
			}
		}
	}
}
