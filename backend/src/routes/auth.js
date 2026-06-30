const express = require('express');
const oauth2Client = require('../config/googleAuth');
const db = require('../config/firestore');
const router = express.Router();

// 1. Generate Auth URL for Client Redirect
router.get('/google', (req, res) => {
  const scopes = [
    'openid',
    'https://www.googleapis.com/auth/userinfo.email',
    'https://www.googleapis.com/auth/calendar.readonly',
    'https://www.googleapis.com/auth/classroom.courses.readonly',
    'https://www.googleapis.com/auth/classroom.student-submissions.me.readonly',
    'https://www.googleapis.com/auth/gmail.readonly'
  ];

  const url = oauth2Client.generateAuthUrl({
    access_type: 'offline',
    scope: scopes,
    prompt: 'consent'
  });

  res.redirect(url);
});

// 2. Handle Google Redirect Callback
router.get('/google/callback', async (req, res) => {
  const { code } = req.query;
  if (!code) {
    return res.status(400).json({ error: 'Authorization code is missing' });
  }

  try {
    // 1. Fetch tokens securely
    const { tokens } = await oauth2Client.getToken(code);
    
    // 2. Decode user email directly from ID Token payload
    if (!tokens.id_token) {
      throw new Error("No id_token returned by Google");
    }
    
    const base64Payload = tokens.id_token.split('.')[1];
    const decodedPayload = Buffer.from(base64Payload, 'base64').toString('utf-8');
    const jsonPayload = JSON.parse(decodedPayload);
    const userEmail = jsonPayload.email || 'siddhartharaju7267@gmail.com';

    // 3. Write tokens straight into Firestore
    await db.collection('users').doc(userEmail).set({
      email: userEmail,
      tokens: tokens,
      updatedAt: new Date().toISOString()
    }, { merge: true });

    res.status(200).json({
      message: 'Authentication successful and securely synchronized to Firestore Database!',
      user: userEmail,
      status: 'Sync Complete'
    });
  } catch (error) {
    console.error('[REMY Auth Error]:', error.message);
    res.status(500).json({ error: 'Failed to exchange authorization token or sync database' });
  }
});

module.exports = router;
