using System;

namespace OpenPmsDentalBusiness {
	///<summary>Rows never edited, just added, unless the wiki page is a draft.  Contains only newest versions of each page and all drafts.</summary>
	[Serializable]
	public class WikiPage:TableBase {
		///<summary>Primary key.</summary>
		[CrudColumn(IsPriKey=true)]
		public long WikiPageNum;
		///<summary>FK to userod.UserNum.</summary>
		public long UserNum {
			get { return GetIfKnown(_userNum,nameof(UserNum)); }
			set { _userNum=value; }
		}
		[ColumnField(nameof(UserNum))]
		private long _userNum;
		///<summary>Must be unique.  Any character is allowed except: \r, \n, and ".  Needs to be tested, especially with apostrophes.</summary>
		public string PageTitle;
		///<summary>Automatically filled from the [[Keywords:]] tab in the PageContent field as page is being saved.</summary>
		public string KeyWords {
			get { return GetIfKnown(_keyWords,nameof(KeyWords)); }
			set { _keyWords=value; }
		}
		[ColumnField(nameof(KeyWords))]
		private string _keyWords;
		///<summary>Content of page stored in "wiki markup language".  This should never be updated, unless it is a draft.  Medtext (16M)</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string PageContent;
		///<summary>The DateTime that the page was saved to the DB.  User can't directly edit.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.DateTEntryEditable)]
		public DateTime DateTimeSaved {
			get { return GetIfKnown(_dateTimeSaved,nameof(DateTimeSaved)); }
			set { _dateTimeSaved=value; }
		}
		[ColumnField(nameof(DateTimeSaved))]
		private DateTime _dateTimeSaved;
		///<summary>This flag will be set when the user archives the WikiPage.</summary>
		public bool IsDeleted {
			get { return GetIfKnown(_isDeleted,nameof(IsDeleted)); }
			set { _isDeleted=value; }
		}
		[ColumnField(nameof(IsDeleted))]
		private bool _isDeleted;
		///<summary>Signifies that the wiki page is a draft, and will only show in the Wiki Drafts form.</summary>
		public bool IsDraft {
			get { return GetIfKnown(_isDraft,nameof(IsDraft)); }
			set { _isDraft=value; }
		}
		[ColumnField(nameof(IsDraft))]
		private bool _isDraft;
		///<summary>Records if a wiki page is locked.  If it is locked, only user swith the WikiAdmin permission are allowed to edit the page</summary>
		public bool IsLocked {
			get { return GetIfKnown(_isLocked,nameof(IsLocked)); }
			set { _isLocked=value; }
		}
		[ColumnField(nameof(IsLocked))]
		private bool _isLocked;
		///<summary>Content of page stored without any HTML markup or wiki page links.  This plain text allows for easier searching.</summary>
		[CrudColumn(SpecialType=CrudSpecialColType.IsText)]
		public string PageContentPlainText {
			get { return GetIfKnown(_pageContentPlainText,nameof(PageContentPlainText)); }
			set { _pageContentPlainText=value; }
		}
		[ColumnField(nameof(PageContentPlainText))]
		private string _pageContentPlainText;

		///<summary></summary>
		public WikiPage Copy() {
			return (WikiPage)MemberwiseClone();
		}

		

	}
}
