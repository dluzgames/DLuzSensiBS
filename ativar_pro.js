const crypto = require('crypto');
const fs = require('fs');
const path = require('path');
const os = require('os');
const { execSync } = require('child_process');

let machineGuid = '';
try {
  const regOutput = execSync('reg query HKLM\\SOFTWARE\\Microsoft\\Cryptography /v MachineGuid').toString();
  const lines = regOutput.split('\n');
  for (const line of lines) {
    if (line.includes('MachineGuid')) {
      const parts = line.trim().split(/\s+/);
      machineGuid = parts[parts.length - 1];
    }
  }
} catch (e) {
  console.log('Erro ao ler MachineGuid:', e.message);
}

console.log('MachineGuid:', machineGuid);

const raw = `${os.hostname()}_${process.env.USERNAME || ''}_${os.cpus().length}_${machineGuid}_${os.release()}`;
const sha = crypto.createHash('sha256').update(raw, 'utf8').digest('hex');
const hwid = sha.substring(0, 16).toUpperCase();

console.log('HWID:', hwid);

const serial = 'SENSI-PRO-DLUZ-2026-VITALICIO';
const dataAtivacao = new Date().toISOString().replace('T', ' ').substring(0, 19);
const tipoChave = 'Vitalício PRO';
const payload = `${serial}|${hwid}|${dataAtivacao}|${tipoChave}`;

const secretSalt = 'DLUZ_SENSI_BS_PRO_2026_MASTER_SECRET_KEY';
const hmac = crypto.createHmac('sha256', secretSalt).update(payload, 'utf8').digest('hex').toUpperCase();

const conteudoLicenca = `${payload}|${hmac}`;
const conteudoCodificado = Buffer.from(conteudoLicenca, 'utf8').toString('base64');

const appData = path.join(process.env.APPDATA, 'DLuzSensiBS');
if (!fs.existsSync(appData)) {
  fs.mkdirSync(appData, { recursive: true });
}

const licensePath = path.join(appData, 'license.lic');
fs.writeFileSync(licensePath, conteudoCodificado, 'utf8');

console.log('✅ LICENÇA GRAVADA EM:', licensePath);
console.log('Conteúdo decodificado:', conteudoLicenca);
