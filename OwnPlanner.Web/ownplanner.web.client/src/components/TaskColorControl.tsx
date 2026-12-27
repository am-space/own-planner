import { useId, useState } from 'react';
import type { ReactNode } from 'react';
import { Button, CircularProgress, ListItemIcon, ListItemText, Menu, MenuItem } from '@mui/material';
import BlockIcon from '@mui/icons-material/Block';
import HelpOutlineIcon from '@mui/icons-material/HelpOutlineOutlined';
import ShieldOutlinedIcon from '@mui/icons-material/ShieldOutlined';
import TrendingUpIcon from '@mui/icons-material/TrendingUp';
import type { TaskClassification } from '../types/api.types';
import { taskColorLabels, taskColorOptions } from './taskColors';

// Each state has its own icon and name, so it never depends on recognizing the color.
const icons: Record<TaskClassification, ReactNode> = {
  Undecided: <HelpOutlineIcon color="disabled" fontSize="small" />,
  Green: <TrendingUpIcon color="success" fontSize="small" />,
  Red: <ShieldOutlinedIcon color="error" fontSize="small" />,
  Excluded: <BlockIcon color="action" fontSize="small" />,
};

interface TaskColorControlProps {
  taskTitle: string;
  value: TaskClassification;
  saving: boolean;
  onSelect: (value: TaskClassification) => void;
}

/**
 * Shows the saved color of a task or series and opens a menu that saves another choice immediately.
 * @requirement TASK-COLOR-07
 */
export default function TaskColorControl({ taskTitle, value, saving, onSelect }: TaskColorControlProps) {
  const [anchor, setAnchor] = useState<HTMLElement | null>(null);
  const menuId = useId();
  const open = Boolean(anchor);

  return (
    <>
      <Button
        size="small"
        color="inherit"
        variant="outlined"
        startIcon={saving ? <CircularProgress size={18} color="inherit" /> : icons[value]}
        aria-label={`Color: ${taskColorLabels[value]}. Change color of ${taskTitle}`}
        aria-haspopup="menu"
        aria-expanded={open}
        aria-controls={open ? menuId : undefined}
        aria-busy={saving}
        // Not `disabled`: that would drop keyboard focus while the choice is being saved.
        aria-disabled={saving}
        onClick={event => { if (!saving) setAnchor(event.currentTarget); }}
        sx={{ minHeight: 40, flexShrink: 0, textTransform: 'none', whiteSpace: 'nowrap', borderColor: 'divider' }}
      >
        {taskColorLabels[value]}
      </Button>
      <Menu
        id={menuId}
        anchorEl={anchor}
        open={open}
        onClose={() => setAnchor(null)}
        slotProps={{ list: { 'aria-label': `Color of ${taskTitle}` } }}
      >
        {taskColorOptions.map(option => (
          <MenuItem
            key={option}
            role="menuitemradio"
            aria-checked={option === value}
            selected={option === value}
            onClick={() => {
              if (!open) return;
              setAnchor(null);
              onSelect(option);
            }}
          >
            <ListItemIcon>{icons[option]}</ListItemIcon>
            <ListItemText>{taskColorLabels[option]}</ListItemText>
          </MenuItem>
        ))}
      </Menu>
    </>
  );
}
