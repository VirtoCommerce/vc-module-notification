# Redacting journal entries written before content isolation

Since content isolation, the notification journal keeps only a marker (`[REDACTED] content-ref:{messageId}`) in `Body` (email) and `Message` (SMS). Entries written by earlier versions still hold the rendered content: password-reset links, sign-in codes, invitation links.

The module doesn't change them on update. Run the script for your database **once, after the update**, to replace that content with `[REDACTED]`. This step is only needed when upgrading from a version without content isolation.

What the script does:

* Changes only entries with status `Sent` or `Error`. Pending entries are delivered from their journal content and redacted after the send attempt.
* Skips entries whose content already starts with `[REDACTED]`, so entries written after the update keep their content reference.
* Walks the table by `Id` in batches of 10,000 rows and commits every batch, so it can run on a live database and can be stopped and run again at any time.

A redacted entry can't be resent: trigger the original action again, for example request a new password reset.

Take a backup first, and run the script while the platform is running the new version, so no instance writes entries in the old format.

## SQL Server

Run without an explicit transaction (each `UPDATE` commits on its own).

```sql
SET NOCOUNT ON;
DECLARE @BatchSize int = 10000;
DECLARE @LastId nvarchar(128) = N'';
DECLARE @NextId nvarchar(128);

WHILE 1 = 1
BEGIN
    SET @NextId = NULL;
    SELECT @NextId = MAX([Id])
    FROM (SELECT TOP (@BatchSize) [Id] FROM [NotificationMessage] WHERE [Id] > @LastId ORDER BY [Id]) AS batch;

    IF @NextId IS NULL BREAK;

    UPDATE [NotificationMessage] SET [Body] = N'[REDACTED]'
    WHERE [Id] > @LastId AND [Id] <= @NextId AND [Status] IN (N'Sent', N'Error')
      AND [Body] IS NOT NULL AND LEFT([Body], 10) <> N'[REDACTED]';

    UPDATE [NotificationMessage] SET [Message] = N'[REDACTED]'
    WHERE [Id] > @LastId AND [Id] <= @NextId AND [Status] IN (N'Sent', N'Error')
      AND [Message] IS NOT NULL AND LEFT([Message], 10) <> N'[REDACTED]';

    SET @LastId = @NextId;
END
```

## PostgreSQL

Run outside an explicit transaction block (for example in `psql` with autocommit on), so `COMMIT` inside the block commits every batch.

```sql
DO $$
DECLARE
    batch_size integer := 10000;
    last_id varchar(128) := '';
    next_id varchar(128);
BEGIN
    LOOP
        SELECT max(batch."Id") INTO next_id
        FROM (SELECT "Id" FROM "NotificationMessage" WHERE "Id" > last_id ORDER BY "Id" LIMIT batch_size) AS batch;

        EXIT WHEN next_id IS NULL;

        UPDATE "NotificationMessage" SET "Body" = '[REDACTED]'
        WHERE "Id" > last_id AND "Id" <= next_id AND "Status" IN ('Sent', 'Error')
          AND "Body" IS NOT NULL AND left("Body", 10) <> '[REDACTED]';

        UPDATE "NotificationMessage" SET "Message" = '[REDACTED]'
        WHERE "Id" > last_id AND "Id" <= next_id AND "Status" IN ('Sent', 'Error')
          AND "Message" IS NOT NULL AND left("Message", 10) <> '[REDACTED]';

        COMMIT;
        last_id := next_id;
    END LOOP;
END $$;
```

## MySQL

MySQL runs loops only in stored programs: the script creates a temporary procedure, calls it and drops it. Run it with autocommit on; the procedure commits every batch.

```sql
DROP PROCEDURE IF EXISTS RedactNotificationJournal;

DELIMITER $$
CREATE PROCEDURE RedactNotificationJournal()
BEGIN
    DECLARE batch_size INT DEFAULT 10000;
    DECLARE last_id VARCHAR(128) DEFAULT '';
    DECLARE next_id VARCHAR(128);

    redact: LOOP
        SET next_id = NULL;
        SELECT MAX(batch.`Id`) INTO next_id
        FROM (SELECT `Id` FROM `NotificationMessage` WHERE `Id` > last_id ORDER BY `Id` LIMIT batch_size) AS batch;

        IF next_id IS NULL THEN
            LEAVE redact;
        END IF;

        UPDATE `NotificationMessage` SET `Body` = '[REDACTED]'
        WHERE `Id` > last_id AND `Id` <= next_id AND `Status` IN ('Sent', 'Error')
          AND `Body` IS NOT NULL AND LEFT(`Body`, 10) <> '[REDACTED]';

        UPDATE `NotificationMessage` SET `Message` = '[REDACTED]'
        WHERE `Id` > last_id AND `Id` <= next_id AND `Status` IN ('Sent', 'Error')
          AND `Message` IS NOT NULL AND LEFT(`Message`, 10) <> '[REDACTED]';

        COMMIT;
        SET last_id = next_id;
    END LOOP;
END$$
DELIMITER ;

CALL RedactNotificationJournal();
DROP PROCEDURE RedactNotificationJournal;
```

## Checking the result

The query returns 0 when every sent or failed entry is redacted (SQL Server syntax; use `left(...)` / `LEFT(...)` the same way on PostgreSQL and MySQL):

```sql
SELECT COUNT(*) FROM [NotificationMessage]
WHERE [Status] IN (N'Sent', N'Error')
  AND ((([Body] IS NOT NULL) AND LEFT([Body], 10) <> N'[REDACTED]')
    OR (([Message] IS NOT NULL) AND LEFT([Message], 10) <> N'[REDACTED]'));
```
