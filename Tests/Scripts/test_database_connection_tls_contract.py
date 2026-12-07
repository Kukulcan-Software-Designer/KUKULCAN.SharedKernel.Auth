from pathlib import Path
import unittest


REPOSITORY_ROOT = Path(__file__).resolve().parents[2]
SCRIPTS = {
    "Linux": REPOSITORY_ROOT / "Documentation/Scripts/configure-database-linux.sh",
    "macOS": REPOSITORY_ROOT / "Documentation/Scripts/configure-database-macos.sh",
    "Windows": REPOSITORY_ROOT / "Documentation/Scripts/Configure-Database-Windows.ps1",
}


class DatabaseConnectionTlsContractTests(unittest.TestCase):
    def read_script(self, platform):
        path = SCRIPTS[platform]
        self.assertTrue(path.is_file(), f"{platform} setup script must exist")
        return path.read_text(encoding="utf-8")

    def test_sql_server_requires_encryption_and_certificate_validation(self):
        for platform in SCRIPTS:
            with self.subTest(platform=platform):
                content = self.read_script(platform)
                self.assertRegex(content, r"(?i)Encrypt=True")
                self.assertRegex(content, r"(?i)TrustServerCertificate=False")
                self.assertNotRegex(content, r"(?i)TrustServerCertificate=True")

    def test_postgresql_requires_full_tls_and_hostname_validation(self):
        for platform in SCRIPTS:
            with self.subTest(platform=platform):
                content = self.read_script(platform)
                self.assertRegex(content, r"(?i)SSL Mode=VerifyFull")

    def test_mysql_requires_full_tls_without_client_certificate_authentication(self):
        for platform in SCRIPTS:
            with self.subTest(platform=platform):
                content = self.read_script(platform)
                self.assertRegex(content, r"(?i)SslMode=VerifyFull")
                self.assertNotRegex(content, r"(?i)(SslCert|SslKey)\s*=")

    def test_server_name_is_operator_supplied_not_hardcoded_to_localhost(self):
        for platform in SCRIPTS:
            with self.subTest(platform=platform):
                content = self.read_script(platform)
                self.assertRegex(content, r"(?i)(read -r.*host|Read-Host.*host)")
                self.assertNotRegex(content, r"(?i)(Server|Host)=localhost")


if __name__ == "__main__":
    unittest.main(verbosity=2)
