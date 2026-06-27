const express = require('express');
const oauth2Client = require('../config/googleAuth');
const router = express.Router();

// 1. Generate Auth URL for Client Redirect
router.get('/google', (req, res) => {
  const scopes = [
    'https://www.googleapis.com/auth/calendar.readonly',
    'https://www.googleapis.com/auth/classroom.courses.readonly',
    'https://www.googleapis.com/auth/classroom.coursework.me.readonly',
    'https://www.googleapis.com/auth/gmail.readonly'
  ];

  const url = oauth2Client.generateAuthUrl({
    access_type: 'offline',
    scope: scopes,
    prompt: 'consent'
  });

  res.status(200).json({ url });
});

// 2. Handle Google Redirect Callback
router.get('/google/callback', async (req, res) => {
  const { code } = req.query;
  if (!code) {
    return res.status(400).json({ error: 'Authorization code is missing' });
  }

  try {
    const { tokens } = await oauth2Client.getToken(code);
    // Offline access type guarantees a refresh token on first consent
    res.status(200).json({
      message: 'Authentication successful',
      tokens
    });
  } catch (error) {
    console.error('[REMY Auth Error]:', error.message);
    res.status(500).json({ error: 'Failed to exchange authorization token' });
  }
});

module.exports = router;
