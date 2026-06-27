const { Firestore } = require('@google-cloud/firestore');
const path = require('path');
require('dotenv').config();

let db;

try {
  // Use service account key if available locally, otherwise fallback to ADC (Application Default Credentials)
  const config = {};
  if (process.env.NODE_ENV !== 'production') {
    config.keyFilename = path.join(__dirname, '../../service-account-key.json');
  } else {
    config.projectId = process.env.PROJECT_ID;
  }

  db = new Firestore(config);
  console.log('[REMY] Firestore Client Initialized Successfully');
} catch (error) {
  console.error('[REMY] Firestore Initialization Error:', error.message);
  process.exit(1);
}

module.exports = db;
