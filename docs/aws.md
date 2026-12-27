# Connect Amazon S3 on Windows or Linux

S3 is optional. Use an approved general-purpose test bucket with existing test objects. Listing and reading can incur charges. The API uses the AWS SDK on your computer. Keep credentials out of Angular, application settings, Git and screenshots.

## What goes where

For an object such as `s3://example-test-bucket/dups-test/report.txt`, use these example settings.

| Value | Example | Where to enter it |
| --- | --- | --- |
| Bucket name | `example-test-bucket` | API variable `Scan__AllowedBuckets__0` and the web form **S3 bucket 1** |
| Bucket region | `eu-north-1` | API variable `AWS__Region` |
| Key prefix | `dups-test/` | Web form **Exact prefix (optional)** and the administrator's access policy |
| API profile | `dups-api` | API variable `AWS_PROFILE` |

Find the **AWS Region** next to your bucket in the S3 console under **General purpose buckets**, or ask the bucket owner. Use the region code, for example `eu-north-1` for Stockholm. The sign-in portal can use a different region. The API has one region setting. Use buckets in that region together.

## 1. Have an administrator authorize the test scope

If you already have a read-only role for this scope, continue to step 2. Otherwise, for a bucket in the same AWS account, ask the administrator to do the following.

1. In IAM Identity Center, open **Permission sets**, select **Create permission set** and choose **Custom permission set**. Under **Inline policy**, paste [s3-read-only.json](s3-read-only.json). Replace both occurrences of `example-test-bucket` and both occurrences of `dups-test/` with the approved bucket and prefix. Keep the final wildcards. Name it `DuplicateFinderReadOnly` and create it.
2. Under **AWS accounts**, select the account holding the bucket, choose **Assign users or groups**, select the user or group and assign that permission set. Provide the user with the AWS access portal start URL, Identity Center region, account and role. See [permission sets](https://docs.aws.amazon.com/singlesignon/latest/userguide/howtocreatepermissionset.html) and [account assignments](https://docs.aws.amazon.com/singlesignon/latest/userguide/assignusers.html).
3. Verify the role has no broader grants. The example allows listing the approved prefix and reading objects there. Keep the bucket private. For customer-managed KMS encryption, the administrator should also check `kms:Decrypt` access on the specific key and its key policy. See [S3 operation permissions](https://docs.aws.amazon.com/AmazonS3/latest/userguide/using-with-s3-policy-actions.html).

The app allowlist limits bucket names. AWS enforces the prefix restriction. If your organization uses another identity provider, ask for an approved temporary AWS CLI profile and use its name in place of `dups-login` below.

## 2. Sign in on the computer running the API

Install [AWS CLI v2](https://docs.aws.amazon.com/cli/latest/userguide/getting-started-install.html) using the Windows MSI or Linux installer. Reopen PowerShell or Bash. Use a clean shell without other AWS access key variables.

```text
aws --version
aws configure sso --profile dups-login
```

For the one-time [SSO wizard](https://docs.aws.amazon.com/cli/latest/userguide/cli-configure-sso.html), choose a session name, enter the administrator's start URL and SSO region, accept the default registration scope and approve the browser login. Choose the assigned account and role. Use your bucket region for the default client region and JSON for output.

Sign in again whenever the session expires. Check the returned account and role before testing access. Replace the example bucket, region and prefix in this command.

```text
aws sso login --profile dups-login
aws sts get-caller-identity --profile dups-login
aws s3api list-objects-v2 --profile dups-login --bucket example-test-bucket --region eu-north-1 --prefix dups-test/ --max-keys 1 --no-paginate --query KeyCount
```

Expect 1 for a populated prefix or 0 for an empty one. Listing alone does not verify object reads.

## 3. Let the .NET API use the signed-in session

Open the existing AWS config file with `notepad.exe "$env:USERPROFILE\.aws\config"` on Windows or `nano ~/.aws/config` on Linux. Preserve existing profiles. Append this section once, using a distinct profile name from the one in step 2.

```ini
[profile dups-api]
credential_process = aws configure export-credentials --profile dups-login --format process
```

The [credential process](https://docs.aws.amazon.com/cli/latest/reference/configure/export-credentials.html) gives the app's SDK temporary credentials through the CLI. Keep the file private. Running the export command directly would print secrets. Verify the second profile with `aws sts get-caller-identity --profile dups-api`. Expect the same account and role.

## 4. Set the bucket and region before starting the API

**Windows PowerShell** — Run in [terminal 1](windows.md#4-start-the-app-each-time) before `dotnet run`.

```powershell
$env:AWS_PROFILE = 'dups-api'
$env:AWS__Region = 'eu-north-1'
$env:Scan__AllowedBuckets__0 = 'example-test-bucket'
```

**Linux Bash** — Run in the API terminal before `dotnet run` or `./start.sh`.

```bash
export AWS_PROFILE=dups-api
export AWS__Region=eu-north-1
export Scan__AllowedBuckets__0=example-test-bucket
```

Replace the example values. For another approved bucket add `Scan__AllowedBuckets__1`. Repeat after opening a new shell. On Linux, `./start.sh` also reads the three settings above from `scripts/.env` as one plain `KEY=value` per line without `export`. Restart the API after changes.

## 5. Check a scan

Open [Duplicate Finder](http://127.0.0.1:4200/duplicates), select **+ Add S3 location**, enter the bare bucket name and the exact prefix including the trailing slash. Leave **Include archive** off for an S3-only check. Choose **Find all duplicates** and scan. With two known identical test objects, expect their two full S3 paths together and no warnings.

- **403 from the app** — Check the exact bucket name against the API allowlist. Omit `s3://` and any path.
- **AccessDenied** — Check the role, prefix spelling and trailing slash. An empty prefix requests the whole bucket and this policy blocks it. If listing works but reads fail, check object and KMS permissions.
- **Expired session or profile error** — Repeat the login and both identity checks. Ensure `aws` is on the API user's PATH. Restart the API.
- **Partial results** — Review warnings before relying on totals. Some objects could not be checked.

Stop the API when finished. On a shared machine, `aws sso logout` clears cached AWS CLI SSO sessions across profiles.
