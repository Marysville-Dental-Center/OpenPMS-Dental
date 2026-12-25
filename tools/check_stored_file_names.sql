-- How many stored names of files the program does not use, because they are not the name of a file in its folder (docs/port-notes/IMG-NAMES.md).
-- It only reads, shows counts and no names, and runs in any client on MariaDB 10.11 or later. NotUsed is 0 in an ordinary database; Blank is a record without a file.
-- The rules are those of CodeBase/Utilities/PathInside.cs and OpenPmsDentalBusiness/Imaging/StoredFiles.cs; StoredFileNameDbTests compares them:
--   file: a plain name (IsFileName); attachment: a plain name, or one in the In or Out folder (IsAttachName); below: a name that may have folders of its own, each a
--   plain name (GetPathBelow). A text (wiki page, e-mail template) counts once when one of the images it names does not follow the last rule.
-- The rows with (src) are texts of e-mails (templates, autographs, dunning messages, the disclaimer and the master template) with a picture whose src names a place
-- (a drive, a share, "..", file:): such a message is not sent (docs/port-notes/EMAIL-PICTURES.md). Web addresses, data: and cid: do not count. A full path into the
-- e-mail pictures' folder itself counts here, but is sent.
SELECT Place,COUNT(*) AS Stored,
	COALESCE(SUM(StoredName<>'' AND (
		(NameRule<>'below' AND CheckedName REGEXP '[\\\\/]')
		OR CheckedName REGEXP '[:\\x00-\\x1F]'
		OR CheckedName REGEXP '^[\\\\/]'
		OR CheckedName REGEXP '[\\\\/]{2}(?![\\\\/]*$)'
		OR CheckedName REGEXP '(^|[\\\\/])[. ]+([\\\\/]|$)'
		OR CheckedName REGEXP '(?i)(^|[\\\\/]) *(CON|PRN|AUX|NUL|CONIN[$]|CONOUT[$]|(COM|LPT)[1-9\\x{B9}\\x{B2}\\x{B3}]) *([.\\\\/]|$)'
	)),0) AS NotUsed,
	COALESCE(SUM(StoredName=''),0) AS Blank
FROM (
	SELECT Place,NameRule,StoredName,
		IF(NameRule='attachment',REGEXP_REPLACE(StoredName,'(?i)^(In|Out)[\\\\/](?=.)',''),StoredName) AS CheckedName
	FROM (
		SELECT 'document.FileName' AS Place,'file' AS NameRule,COALESCE(FileName,'') AS StoredName FROM document
		UNION ALL SELECT 'eobattach.FileName','file',COALESCE(FileName,'') FROM eobattach
		UNION ALL SELECT 'ehramendment.FileName','file',COALESCE(FileName,'') FROM ehramendment
		UNION ALL SELECT 'patient.ImageFolder','file',COALESCE(ImageFolder,'') FROM patient
		UNION ALL SELECT 'emailattach.ActualFileName','attachment',COALESCE(ActualFileName,'') FROM emailattach
		UNION ALL SELECT 'claimattach.ActualFileName','attachment',COALESCE(ActualFileName,'') FROM claimattach
		UNION ALL SELECT 'claimformitem.ImageFileName','below',ImageFileName FROM claimformitem WHERE ImageFileName<>''
		UNION ALL SELECT 'sheetfielddef.FieldName (images)','below',COALESCE(FieldName,'') FROM sheetfielddef WHERE FieldType=4
		UNION ALL SELECT 'sheetfield.FieldName (images)','below',COALESCE(FieldName,'') FROM sheetfield WHERE FieldType=4
		UNION ALL SELECT 'lettermerge.TemplateName','below',COALESCE(TemplateName,'') FROM lettermerge
		UNION ALL SELECT 'lettermerge.DataFileName','below',COALESCE(DataFileName,'') FROM lettermerge
		UNION ALL SELECT 'medlab.FileName','below',COALESCE(FileName,'') FROM medlab
		UNION ALL SELECT 'maintrecordvalue.ValueText (attachments)','file',ValueText FROM maintrecordvalue WHERE FieldType=4
		UNION ALL SELECT 'maintstep.ImageFileName','file',ImageFileName FROM maintstep
		UNION ALL SELECT 'transactioninvoice.FileName (kept in the database)','file',FileName FROM transactioninvoice WHERE FilePath=''
		UNION ALL SELECT 'program.PluginDllName','below',PluginDllName FROM program WHERE PluginDllName<>''
		UNION ALL SELECT 'patient.TrophyFolder','below',TrophyFolder FROM patient WHERE TrophyFolder<>''
	) AS storednames
) AS checkednames
GROUP BY Place
UNION ALL
SELECT Place,COUNT(*),
	COALESCE(SUM(Text REGEXP '(?i)\\[\\[img:(?!https?:)([\\\\/]|[^\\]]*[:\\x00-\\x1F]|[^\\]]*[\\\\/]{2}[^\\\\/\\]]|([^\\]]*[\\\\/])?[. ]+[\\\\/\\]]|([^\\]]*[\\\\/])? *(CON|PRN|AUX|NUL|CONIN[$]|CONOUT[$]|(COM|LPT)[1-9]) *[.\\\\/\\]])'),0),0
FROM (
	SELECT 'wikipage.PageContent (images)' AS Place,PageContent AS Text FROM wikipage WHERE PageContent LIKE '%[[img:%'
	UNION ALL SELECT 'emailtemplate.BodyText (images)',BodyText FROM emailtemplate WHERE BodyText LIKE '%[[img:%'
) AS texts
GROUP BY Place
UNION ALL
SELECT Place,COUNT(*),
	COALESCE(SUM(Text REGEXP '(?i)<img\\b[^<]*?(?<![\\w-])src\\s*+=\\s*+("\\s*+(?!(?!file:)[a-z][a-z0-9+.-]+:)([\\\\/]|[^"]*(:|[\\\\/]{2}|[\\\\/]")|([^"]*[\\\\/])?[. ]+([\\\\/]|"))|''\\s*+(?!(?!file:)[a-z][a-z0-9+.-]+:)([\\\\/]|[^'']*(:|[\\\\/]{2}|[\\\\/]'')|([^'']*[\\\\/])?[. ]+([\\\\/]|''))|(?!["''])\\s*+(?!(?!file:)[a-z][a-z0-9+.-]+:)([\\\\/]|[^\\s"''>]*(:|[\\\\/]{2}|[\\\\/][\\s>])|([^\\s"''>]*[\\\\/])?[. ]+([\\\\/]|[\\s>])))'),0),0
FROM (
	SELECT 'emailtemplate.BodyText (src)' AS Place,BodyText AS Text FROM emailtemplate WHERE BodyText LIKE '%<img%'
	UNION ALL SELECT 'emailautograph.AutographText (src)',AutographText FROM emailautograph WHERE AutographText LIKE '%<img%'
	UNION ALL SELECT 'dunning.EmailBody (src)',EmailBody FROM dunning WHERE EmailBody LIKE '%<img%'
	UNION ALL SELECT 'preference.ValueString (src)',ValueString FROM preference WHERE PrefName LIKE '%Email%' AND ValueString LIKE '%<img%'
) AS sources
GROUP BY Place
ORDER BY Place;
