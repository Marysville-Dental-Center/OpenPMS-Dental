-- How many stored names of images the program does not use, because they are not the name of a file in its folder (docs/port-notes/IMG-NAMES.md).
-- It only reads, shows counts and no names, and runs in any client on MariaDB 10.11 or later. NotUsed is 0 in an ordinary database; Blank is a record without a file.
-- The rule is PathInside.IsFileName (CodeBase/Utilities/PathInside.cs); StoredFileNameDbTests compares the two.
SELECT Place,COUNT(*) AS Stored,
	COALESCE(SUM(StoredName<>'' AND (
		StoredName REGEXP '[\\\\/:\\x00-\\x1F]'
		OR StoredName REGEXP '^[. ]+$'
		OR StoredName REGEXP '(?i)^ *(CON|PRN|AUX|NUL|CONIN[$]|CONOUT[$]|(COM|LPT)[1-9\\x{B9}\\x{B2}\\x{B3}]) *([.]|$)'
	)),0) AS NotUsed,
	COALESCE(SUM(StoredName=''),0) AS Blank
FROM (
	SELECT 'document.FileName' AS Place,COALESCE(FileName,'') AS StoredName FROM document
	UNION ALL SELECT 'eobattach.FileName',COALESCE(FileName,'') FROM eobattach
	UNION ALL SELECT 'ehramendment.FileName',COALESCE(FileName,'') FROM ehramendment
	UNION ALL SELECT 'patient.ImageFolder',COALESCE(ImageFolder,'') FROM patient
) AS storednames
GROUP BY Place ORDER BY Place;
