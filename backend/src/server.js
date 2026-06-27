const express = require('express');
const cors = require('cors');
require('dotenv').config();

// Initialize Database, AI & Security Configs
const db = require('./config/firestore');
const geminiModel = require('./services/geminiService');
const oauth2Client = require('./config/googleAuth');

// Import Routes
const authRoutes = require('./routes/auth');
const taskRoutes = require('./routes/tasks');
const chatRoutes = require('./routes/chat');

const app = express();
const PORT = process.env.PORT || 5000;

// Middleware
app.use(cors());
app.use(express.json());

// Routes Mount
app.use('/api/auth', authRoutes);
app.use('/api/tasks', taskRoutes);
app.use('/api/chat', chatRoutes);

// Base Health Check Route
app.get('/health', (req, res) => {
  res.status(200).json({ status: 'OK', message: 'REMY Backend Engine Operational' });
});

// Start Server
app.listen(PORT, () => {
  console.log(`[REMY] Server running in ${process.env.NODE_ENV || 'development'} mode on port ${PORT}`);
});
